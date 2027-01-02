using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ProcessRunnerTests : IDisposable
{
    private static readonly TimeSpan Generous = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan Short = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan TimeForTheLateFile = TimeSpan.FromSeconds(4);

    private static readonly TimeSpan PauseBetweenLooks = TimeSpan.FromMilliseconds(50);

    private const int OutputCapCharacters = 1000;

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-process");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Assert_exit_code_output_and_errors_are_kept()
    {
        ProcessOutcome outcome = await RunShellAsync("echo shelf; echo broken >&2; exit 3", Generous);

        Assert.Equal(new Finished(ExitCode: 3, Output: "shelf\n", Errors: "broken\n"), outcome);
    }

    [Fact]
    public async Task Assert_input_and_output_are_utf8_without_a_mark()
    {
        ProcessOutcome outcome = await RunShellAsync("cat", Generous, input: "ä €");

        Assert.Equal(new Finished(ExitCode: 0, Output: "ä €", Errors: ""), outcome);
    }

    [Fact]
    public async Task Assert_a_program_that_ignores_a_long_input_is_finished()
    {
        string longerThanAPipeHolds = new string('a', 1_000_000);

        ProcessOutcome outcome = await RunShellAsync("exit 0", Generous, input: longerThanAPipeHolds);

        Assert.IsType<Finished>(outcome);
    }

    [Fact]
    public async Task Assert_only_the_given_variables_reach_the_program()
    {
        ProcessOutcome outcome = await RunShellAsync("echo \"$SHELF|$HOME\"", Generous);

        Assert.Equal("oak|\n", outcome.Output);
    }

    [Fact]
    public async Task Assert_a_child_holding_the_output_open_cannot_outlast_the_limit()
    {
        Stopwatch watch = Stopwatch.StartNew();

        ProcessOutcome outcome = await RunShellAsync(
            "echo started; while :; do echo beat >> beats; sleep 0.1; done & wait",
            Short);

        Assert.Equal(new TimedOut(Output: "started\n", Errors: ""), outcome);
        Assert.True(watch.Elapsed < LongestWait, $"It took {watch.Elapsed}.");
        await AssertNothingBeatsAsync();
    }

    [Fact]
    public async Task Assert_a_child_left_behind_does_not_keep_a_finished_program_waiting()
    {
        Stopwatch watch = Stopwatch.StartNew();

        ProcessOutcome outcome = await RunShellAsync("echo done; sleep 15 &", Generous);

        Assert.Equal(new Finished(ExitCode: 0, Output: "done\n", Errors: ""), outcome);
        Assert.True(watch.Elapsed < LongestWait, $"It took {watch.Elapsed}.");
    }

    [Theory]
    [InlineData("sh beat.sh > /dev/null 2>&1 &")]
    [InlineData("(sh beat.sh > /dev/null 2>&1 &)")]
    [InlineData("setsid sh beat.sh > /dev/null 2>&1 &")]
    public async Task Assert_a_program_left_in_the_background_is_stopped(string leave)
    {
        SkipWithoutLinux();
        WriteBeatScript();

        ProcessOutcome outcome = await RunShellAsync($"{leave}\nuntil [ -s beats ]; do sleep 0.05; done", Generous);

        Assert.IsType<Finished>(outcome);
        await AssertNothingBeatsAsync();
    }

    [Fact]
    public async Task Assert_a_program_left_in_the_background_is_stopped_at_the_time_limit()
    {
        SkipWithoutLinux();
        WriteBeatScript();

        // The parentheses end the parent, so that stopping the process tree does not reach the program.
        ProcessOutcome outcome = await RunShellAsync("(setsid sh beat.sh > /dev/null 2>&1 &)\nsleep 30", Short);

        Assert.IsType<TimedOut>(outcome);
        await AssertNothingBeatsAsync();
    }

    [Fact]
    public async Task Assert_a_program_left_in_the_background_is_stopped_after_the_first_line()
    {
        SkipWithoutLinux();
        WriteBeatScript();
        ProcessRequest request = CreateShellRequest(
            "(setsid sh beat.sh > /dev/null 2>&1 &)\nuntil [ -s beats ]; do sleep 0.05; done\necho ready\nsleep 30",
            Generous);

        ProcessOutcome outcome = await ProcessRunner.RunToFirstLineAsync(request);

        Assert.Equal("ready\n", outcome.Output);
        await AssertNothingBeatsAsync();
    }

    [Fact]
    public async Task Assert_the_end_of_one_run_leaves_another_runs_programs_alone()
    {
        SkipWithoutLinux();
        WriteBeatScript();
        Task<ProcessOutcome> longer = RunShellAsync(
            "(setsid sh beat.sh > /dev/null 2>&1 &)\nuntil [ -e go ]; do sleep 0.05; done\necho done",
            Generous);
        await WaitForBeatsAsync();

        await RunShellAsync("echo short", Generous);

        await AssertBeatsGoOnAsync();
        TestFile.Write(Path.Combine(_folder.Path, "go"), "");
        Assert.Equal(new Finished(ExitCode: 0, Output: "done\n", Errors: ""), await longer);
    }

    [Fact]
    public async Task Assert_a_program_that_cannot_be_stopped_fails_the_run()
    {
        SkipWithoutLinux();
        Action<int> mockKill = _ => { };
        using LinuxProgramTree programs = new LinuxProgramTree(mockKill, Short);
        using Process process = new Process { StartInfo = new ProcessStartInfo("sleep", ["30"]) };
        programs.Start(process);

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(programs.StopAllAsync);

        process.Kill();
        Assert.Contains($"{process.Id}", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_windows_stops_a_program_whose_parent_has_ended()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows holds the programs of a run in a job.");
        TestFile.Write(
            Path.Combine(_folder.Path, "middle.cmd"),
            "@start \"\" /b cmd /c late.cmd >nul 2>&1\r\n:wait\r\n@if not exist started goto wait\r\n");
        TestFile.Write(
            Path.Combine(_folder.Path, "late.cmd"),
            "@echo started>started\r\n@ping -n 3 127.0.0.1 >nul\r\n@echo late>late\r\n");

        ProcessRequest request = CreateRequest("cmd", ["/c", "cmd", "/c", "middle.cmd"], "", Generous);
        ProcessOutcome outcome = await ProcessRunner.RunAsync(request);

        Assert.IsType<Finished>(outcome);
        Assert.True(File.Exists(Path.Combine(_folder.Path, "started")));
        await Task.Delay(TimeForTheLateFile, TestContext.Current.CancellationToken);
        Assert.False(File.Exists(Path.Combine(_folder.Path, "late")));
    }

    [Fact]
    public async Task Assert_a_program_printing_past_the_output_cap_is_stopped()
    {
        Stopwatch watch = Stopwatch.StartNew();
        ProcessRequest request = CreateShellRequest("while :; do echo shelf; echo broken >&2; done", Generous);

        ProcessOutcome outcome = await RunAsync(request with { OutputLimit = OutputCapCharacters });

        Assert.IsType<OverOutputLimit>(outcome);
        Assert.Equal(OutputCapCharacters, outcome.Output.Length + outcome.Errors.Length);
        Assert.True(watch.Elapsed < LongestWait, $"It took {watch.Elapsed}.");
    }

    [Fact]
    public async Task Assert_output_of_exactly_the_cap_is_kept()
    {
        ProcessRequest request = CreateShellRequest("printf shelf", Generous);

        ProcessOutcome outcome = await RunAsync(request with { OutputLimit = "shelf".Length });

        Assert.Equal(new Finished(ExitCode: 0, Output: "shelf", Errors: ""), outcome);
    }

    [Fact]
    public async Task Assert_one_character_past_the_output_cap_fails_a_program_that_has_ended()
    {
        ProcessRequest request = CreateShellRequest("printf shelf", Generous);

        ProcessOutcome outcome = await RunAsync(request with { OutputLimit = "shelf".Length - 1 });

        Assert.Equal(new OverOutputLimit(Output: "shel", Errors: ""), outcome);
    }

    [Fact]
    public async Task Assert_the_last_line_is_found_after_other_lines()
    {
        ProcessRequest request = CreateShellRequest("echo shelf; echo ready; sleep 30", Generous);

        ProcessOutcome outcome = await RunAsync(request with { IsLastLine = line => line == "ready" });

        Assert.Equal(new CutShort(Output: "shelf\nready\n", Errors: ""), outcome);
    }

    [Fact]
    public async Task Assert_a_running_program_is_stopped_when_the_request_says_so()
    {
        Stopwatch watch = Stopwatch.StartNew();
        using CancellationTokenSource stop = new CancellationTokenSource(PauseBetweenLooks);

        ProcessOutcome outcome = await RunAsync(CreateShellRequest("sleep 30", Generous) with { Stop = stop.Token });

        Assert.IsType<CutShort>(outcome);
        Assert.True(watch.Elapsed < LongestWait, $"It took {watch.Elapsed}.");
    }

    [Fact]
    public async Task Assert_a_running_program_that_fills_the_drive_is_stopped()
    {
        Stopwatch watch = Stopwatch.StartNew();
        ProcessRequest request = CreateShellRequest("touch filled; sleep 30", Generous);
        DiskSpace disk = MockDisk.FilledOnceExists(Path.Combine(_folder.Path, "filled"));

        ProcessOutcome outcome = await RunAsync(request with { Disk = disk with { Interval = PauseBetweenLooks } });

        Assert.IsType<FilledDisk>(outcome);
        Assert.True(watch.Elapsed < LongestWait, $"It took {watch.Elapsed}.");
    }

    [Fact]
    public async Task Assert_a_program_that_fills_the_drive_and_ends_before_the_next_look_fails()
    {
        ProcessRequest request = CreateShellRequest("touch filled", Generous);
        DiskSpace disk = MockDisk.FilledOnceExists(Path.Combine(_folder.Path, "filled"));

        ProcessOutcome outcome = await RunAsync(request with { Disk = disk with { Interval = Generous } });

        Assert.IsType<FilledDisk>(outcome);
    }

    [Fact]
    public async Task Assert_a_program_that_starts_below_the_floor_is_not_stopped_for_it()
    {
        ProcessRequest request = CreateShellRequest("sleep 0.5; echo removed", Generous);

        ProcessOutcome outcome = await RunAsync(
            request with { Disk = MockDisk.Full with { Interval = PauseBetweenLooks } });

        Assert.Equal(new Finished(ExitCode: 0, Output: "removed\n", Errors: ""), outcome);
    }

    [Fact]
    public async Task Assert_a_missing_program_is_not_started()
    {
        ProcessOutcome outcome = await ProcessRunner.RunAsync(CreateRequest("no-such-program", [], "", Generous));

        Assert.Contains("no-such-program", Assert.IsType<NotStarted>(outcome).Reason, StringComparison.Ordinal);
    }

    private static void SkipWithoutLinux() =>
        Assert.SkipUnless(OperatingSystem.IsLinux(), "A program left in the background is found through /proc.");

    private Task<ProcessOutcome> RunShellAsync(string script, TimeSpan limit, string input = "") =>
        RunAsync(CreateShellRequest(script, limit, input));

    private static Task<ProcessOutcome> RunAsync(ProcessRequest shellRequest)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "sh is not on the PATH of Windows.");
        return ProcessRunner.RunAsync(shellRequest);
    }

    private ProcessRequest CreateShellRequest(string script, TimeSpan limit, string input = "") =>
        CreateRequest("sh", ["-c", script], input, limit);

    private ProcessRequest CreateRequest(string program, string[] arguments, string input, TimeSpan limit)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PATH"] = Environment.GetEnvironmentVariable("PATH") ?? "",
            ["SHELF"] = "oak",
            // Windows programs such as ping do not work without it.
            ["SystemRoot"] = Environment.GetEnvironmentVariable("SystemRoot") ?? "",
        };
        return new ProcessRequest(program, arguments, environment, _folder.Path, input, limit);
    }

    // It ends by itself once the test folder is deleted, also when a test fails to stop it.
    private void WriteBeatScript() =>
        TestFile.Write(Path.Combine(_folder.Path, "beat.sh"), "while echo beat >> beats; do sleep 0.1; done\n");

    private long CountBeatBytes()
    {
        FileInfo beats = new FileInfo(Path.Combine(_folder.Path, "beats"));
        return beats.Exists ? beats.Length : 0;
    }

    private async Task WaitForBeatsAsync()
    {
        using CancellationTokenSource limit = new CancellationTokenSource(LongestWait);
        while (CountBeatBytes() == 0)
        {
            await Task.Delay(PauseBetweenLooks, limit.Token);
        }
    }

    private async Task AssertNothingBeatsAsync()
    {
        long bytesAtTheEnd = CountBeatBytes();
        await Task.Delay(Short, TestContext.Current.CancellationToken);
        Assert.Equal(bytesAtTheEnd, CountBeatBytes());
    }

    private async Task AssertBeatsGoOnAsync()
    {
        long bytesBefore = CountBeatBytes();
        await Task.Delay(Short, TestContext.Current.CancellationToken);
        Assert.True(CountBeatBytes() > bytesBefore, "The other run's program was stopped.");
    }
}
