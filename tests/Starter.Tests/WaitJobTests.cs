using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Starter.Tests;

public sealed class WaitJobTests : IDisposable
{
    private const string TimeoutOption = "--timeout";
    private const string ToolFile = "wait-job/WaitJob.cs";

    private static readonly string[] TwelveSteps = [.. Enumerable.Range(1, 12).Select(step => $"step {step}")];

    private readonly List<string> _folders = [];

    private string _log = "";

    public WaitJobTests() => Assert.SkipWhen(OperatingSystem.IsWindows(), "The jobs are shell commands.");

    public void Dispose()
    {
        foreach (string folder in _folders)
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Assert_a_successful_job_gives_one_line_and_a_log_with_all_output()
    {
        ProgramRun run = RunShell(Print("soup\n"), PrintError("burnt\n"));

        Assert.Matches(@"^ok after \d+ s, all output in \S+\n$", run.Output);
        string[] logged = File.ReadAllLines(_log);
        Assert.Contains("soup", logged);
        Assert.Contains("burnt", logged);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_failed_job_shows_its_last_10_lines_and_keeps_its_exit_code()
    {
        string printed = string.Concat(TwelveSteps.Select(step => $"{step}\n"));

        ProgramRun run = RunShell(Print(printed), "exit 3");

        string[] lines = run.Output.TrimEnd('\n').Split('\n');
        Assert.Matches(@"^failed with exit code 3 after \d+ s, all output in \S+:$", lines[0]);
        Assert.Equal(TwelveSteps[^10..], lines[1..]);
        Assert.Equal(TwelveSteps.Length, File.ReadAllLines(_log).Length);
        Assert.Equal(3, run.ExitCode);
    }

    [Fact]
    public async Task Assert_a_job_over_the_limit_is_stopped_with_the_processes_it_started()
    {
        string late = Path.Combine(CreateFolder(), "late");

        ProgramRun run = RunScript([
            TimeoutOption,
            "0.02",
            .. BuildShellCommand(
                Print("started\n"),
                StartInBackground(Sleep(seconds: 4), CreateFile(late)),
                Sleep(seconds: 60))]);

        Assert.Matches(@"^stopped at the time limit after \d+ s, all output in \S+:\nstarted\n$", run.Output);
        Assert.Equal(124, run.ExitCode);
        await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(File.Exists(late));
    }

    [Fact]
    public void Assert_arguments_reach_the_job_unchanged()
    {
        RunScript("printf", "%s\\n", "apple pie", "\"soup\"", "$HOME", "*");

        Assert.Equal(["apple pie", "\"soup\"", "$HOME", "*"], File.ReadAllLines(_log));
    }

    [Fact]
    public void Assert_a_process_left_behind_does_not_delay_the_result()
    {
        Stopwatch watch = Stopwatch.StartNew();

        ProgramRun run = RunShell(StartInBackground(Sleep(seconds: 40)), Print("served\n"));

        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(30));
        Assert.Contains("served", File.ReadAllLines(_log));
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_last_line_without_a_break_is_kept_beside_a_process_left_behind()
    {
        ProgramRun run = RunShell(
            StartInBackground(Sleep(seconds: 5)),
            Print("building\nerror: no soup"),
            "exit 1");

        Assert.EndsWith(":\nbuilding\nerror: no soup\n", run.Output);
        Assert.Equal("building\nerror: no soup\n", File.ReadAllText(_log));
    }

    [Fact]
    public void Assert_an_error_in_the_middle_of_a_line_does_not_cut_it()
    {
        RunShell(
            Print("baking... "),
            Sleep(seconds: 1),
            PrintError("oven hot\n"),
            Sleep(seconds: 1),
            Print("done\n"));

        Assert.Equal(["oven hot", "baking... done"], File.ReadAllLines(_log));
    }

    [Fact]
    public void Assert_every_step_of_a_progress_display_counts_as_a_line()
    {
        string progress = string.Concat(TwelveSteps.Select(step => $"{step}\r"));

        ProgramRun run = RunShell(Print(progress), "exit 1");

        string[] lines = run.Output.TrimEnd('\n').Split('\n');
        Assert.Equal(TwelveSteps[^10..], lines[1..]);
    }

    [Fact]
    public void Assert_a_windows_line_break_split_between_two_reads_ends_one_line()
    {
        RunShell(Print("soup\r"), Sleep(seconds: 1), Print("\n\nbread\r\n"));

        Assert.Equal(["soup", "", "bread"], File.ReadAllLines(_log));
    }

    [Fact]
    public void Assert_two_unfinished_lines_stay_apart()
    {
        RunShell(Print("soup"), PrintError("burnt"));

        Assert.Equal(["burnt", "soup"], File.ReadAllLines(_log).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Assert_a_long_line_stays_whole()
    {
        string dough = new string('a', 5000);

        ProgramRun run = RunShell(
            Print(dough),
            Sleep(seconds: 1),
            PrintError("burnt\n"),
            Sleep(seconds: 1),
            Print("done\n"),
            "exit 1");

        Assert.EndsWith($":\nburnt\n{dough}done\n", run.Output);
        Assert.Equal(["burnt", $"{dough}done"], File.ReadAllLines(_log));
    }

    [Fact]
    public void Assert_a_job_that_asks_for_input_gets_none()
    {
        ProcessStartInfo start = ToolLauncher.PrepareStartWithTypedInput(
            toolFile: ToolFile,
            workingFolder: CreateFolder(),
            TimeoutOption,
            "0.5",
            "cat");

        ProgramRun run = StartAndKeepLog(start);

        Assert.StartsWith("ok after ", run.Output);
        Assert.Empty(File.ReadAllText(_log));
    }

    [Theory]
    [InlineData(new string[0], "No program given")]
    [InlineData(new[] { TimeoutOption, "5" }, "No program given")]
    [InlineData(new[] { "" }, "No program given")]
    [InlineData(new[] { "no-such-program" }, "Cannot start no-such-program: ")]
    [InlineData(new[] { TimeoutOption, "0", "true" }, "Not a time limit in minutes: 0")]
    [InlineData(new[] { TimeoutOption, "-1", "true" }, "Not a time limit in minutes: -1")]
    [InlineData(new[] { TimeoutOption, "soon", "true" }, "Not a time limit in minutes: soon")]
    [InlineData(new[] { TimeoutOption, "NaN", "true" }, "Not a time limit in minutes: NaN")]
    [InlineData(new[] { TimeoutOption, "1e9", "true" }, "Not a time limit in minutes: 1e9")]
    public void Assert_a_job_that_cannot_run_gives_one_line_and_exit_code_2(string[] arguments, string expected)
    {
        ProgramRun run = RunScript(arguments);

        Assert.StartsWith(expected, run.Output);
        Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
        Assert.Equal(2, run.ExitCode);
    }

    private static string Print(string text) => $"printf '{text}'";

    private static string PrintError(string text) => $"{Print(text)} >&2";

    private static string Sleep(int seconds) => $"sleep {seconds}";

    private static string CreateFile(string path) => $"touch '{path}'";

    private static string StartInBackground(params string[] commands) => $"{{ ({string.Join("; ", commands)}) & }}";

    private static string[] BuildShellCommand(params string[] commands) => ["sh", "-c", string.Join("; ", commands)];

    private ProgramRun RunShell(params string[] commands) => RunScript(BuildShellCommand(commands));

    private ProgramRun RunScript(params string[] arguments)
    {
        ProcessStartInfo start = ToolLauncher.PrepareStart(
            toolFile: ToolFile,
            workingFolder: CreateFolder(),
            arguments);
        return StartAndKeepLog(start);
    }

    private ProgramRun StartAndKeepLog(ProcessStartInfo start)
    {
        ProgramRun run = ProgramRun.Start(start);
        _log = Regex.Match(run.Output, "all output in (.+?):?\n").Groups[1].Value;
        if (_log.Length > 0)
        {
            _folders.Add(Path.Combine(_log, ".."));
        }

        return run;
    }

    private string CreateFolder()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        _folders.Add(folder);
        return folder;
    }
}
