using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Starter.Tests;

public sealed class WaitJobTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    private string? _log;

    public WaitJobTests() => Assert.SkipWhen(OperatingSystem.IsWindows(), "The jobs are shell commands.");

    public void Dispose()
    {
        if (_log is not null)
        {
            Directory.Delete(Path.GetDirectoryName(_log) ?? _log, recursive: true);
        }

        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Assert_a_successful_job_gives_one_line_and_a_log_with_all_output()
    {
        ProgramRun run = RunScript("sh", "-c", "echo soup; echo burnt >&2");

        Assert.Matches(@"^ok after \d+ s, all output in \S+\n$", run.Output);
        string[] logged = File.ReadAllLines(ReadLogPath(run));
        Assert.Contains("soup", logged);
        Assert.Contains("burnt", logged);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_failed_job_shows_its_last_10_lines_and_keeps_its_exit_code()
    {
        ProgramRun run = RunScript("sh", "-c", "for i in 1 2 3 4 5 6 7 8 9 10 11 12; do echo step $i; done; exit 3");

        string[] lines = run.Output.TrimEnd('\n').Split('\n');
        Assert.Matches(@"^failed with exit code 3 after \d+ s, all output in \S+:$", lines[0]);
        Assert.Equal(Enumerable.Range(3, 10).Select(step => $"step {step}"), lines[1..]);
        Assert.Equal(12, File.ReadAllLines(ReadLogPath(run)).Length);
        Assert.Equal(3, run.ExitCode);
    }

    [Fact]
    public async Task Assert_a_job_over_the_limit_is_stopped_with_the_processes_it_started()
    {
        string late = Path.Combine(_folder, "late");

        ProgramRun run = RunScript(
            "--timeout",
            "0.02",
            "sh",
            "-c",
            "echo started; (sleep 4; touch \"$0\") & sleep 60",
            late);

        Assert.Matches(@"^stopped at the time limit after \d+ s, all output in \S+:\nstarted\n$", run.Output);
        ReadLogPath(run);
        Assert.Equal(124, run.ExitCode);
        await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(File.Exists(late));
    }

    [Fact]
    public void Assert_arguments_reach_the_job_unchanged()
    {
        ProgramRun run = RunScript("printf", "%s\\n", "apple pie", "\"soup\"", "$HOME", "*");

        Assert.Equal(["apple pie", "\"soup\"", "$HOME", "*"], File.ReadAllLines(ReadLogPath(run)));
    }

    [Fact]
    public void Assert_a_process_left_behind_does_not_delay_the_result()
    {
        Stopwatch watch = Stopwatch.StartNew();

        ProgramRun run = RunScript("sh", "-c", "sleep 40 & echo served");

        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(30));
        Assert.Contains("served", File.ReadAllLines(ReadLogPath(run)));
        Assert.Equal(0, run.ExitCode);
    }

    [Theory]
    [InlineData(new string[0], "No program given")]
    [InlineData(new[] { "--timeout", "5" }, "No program given")]
    [InlineData(new[] { "no-such-program" }, "Cannot start no-such-program: ")]
    [InlineData(new[] { "--timeout", "0", "true" }, "Not a time limit in minutes: 0")]
    [InlineData(new[] { "--timeout", "-1", "true" }, "Not a time limit in minutes: -1")]
    [InlineData(new[] { "--timeout", "soon", "true" }, "Not a time limit in minutes: soon")]
    [InlineData(new[] { "--timeout", "NaN", "true" }, "Not a time limit in minutes: NaN")]
    [InlineData(new[] { "--timeout", "1e9", "true" }, "Not a time limit in minutes: 1e9")]
    public void Assert_a_job_that_cannot_run_gives_one_line_and_exit_code_2(string[] arguments, string expected)
    {
        ProgramRun run = RunScript(arguments);

        Assert.StartsWith(expected, run.Output);
        Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
        Assert.Equal(2, run.ExitCode);
    }

    private string ReadLogPath(ProgramRun run)
    {
        _log = Regex.Match(run.Output, "all output in (.+?):?\n").Groups[1].Value;
        return _log;
    }

    private ProgramRun RunScript(params string[] arguments) =>
        ProgramRun.Start(ProgramRun.PrepareScript("wait-job/WaitJob.cs", _folder, arguments));
}
