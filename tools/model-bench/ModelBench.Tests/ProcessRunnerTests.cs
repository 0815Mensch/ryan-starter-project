using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class ProcessRunnerTests : IDisposable
{
    private static readonly TimeSpan Generous = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan Short = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(10);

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
        string beats = Path.Combine(_folder.Path, "beats");
        Stopwatch watch = Stopwatch.StartNew();

        ProcessOutcome outcome = await RunShellAsync(
            "echo started; while :; do echo beat >> beats; sleep 0.1; done & wait",
            Short);

        Assert.Equal(new TimedOut(Output: "started\n", Errors: ""), outcome);
        Assert.True(watch.Elapsed < LongestWait, $"It took {watch.Elapsed}.");
        long lengthAtTheEnd = new FileInfo(beats).Length;
        await Task.Delay(Short, TestContext.Current.CancellationToken);
        Assert.Equal(lengthAtTheEnd, new FileInfo(beats).Length);
    }

    [Fact]
    public async Task Assert_a_child_left_behind_does_not_keep_a_finished_program_waiting()
    {
        Stopwatch watch = Stopwatch.StartNew();

        ProcessOutcome outcome = await RunShellAsync("echo done; sleep 15 &", Generous);

        Assert.Equal(new Finished(ExitCode: 0, Output: "done\n", Errors: ""), outcome);
        Assert.True(watch.Elapsed < LongestWait, $"It took {watch.Elapsed}.");
    }

    [Fact]
    public async Task Assert_a_missing_program_is_not_started()
    {
        ProcessOutcome outcome = await ProcessRunner.RunAsync(CreateRequest("no-such-program", [], "", Generous));

        Assert.Contains("no-such-program", Assert.IsType<NotStarted>(outcome).Reason, StringComparison.Ordinal);
    }

    private Task<ProcessOutcome> RunShellAsync(string script, TimeSpan limit, string input = "")
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "sh is not on the PATH of Windows.");
        return ProcessRunner.RunAsync(CreateRequest("sh", ["-c", script], input, limit));
    }

    private ProcessRequest CreateRequest(string program, string[] arguments, string input, TimeSpan limit)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PATH"] = Environment.GetEnvironmentVariable("PATH") ?? "",
            ["SHELF"] = "oak",
        };
        return new ProcessRequest(program, arguments, environment, _folder.Path, input, limit);
    }
}
