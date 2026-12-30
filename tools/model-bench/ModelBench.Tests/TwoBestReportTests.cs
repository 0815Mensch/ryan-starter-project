using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions.Wrappers;
using static ModelBench.Tests.StageReportFixtures;

namespace ModelBench.Tests;

public sealed class TwoBestReportTests : IDisposable
{
    private const string IgnoringLine =
        "Two best without the subagent condition, for comparison and not recorded: ";

    private readonly TemporaryFolder _results = TemporaryFolder.Create("test-two-best-report");

    public void Dispose() => _results.Dispose();

    [Fact]
    public async Task Assert_the_two_best_without_the_subagent_condition_are_shown_beside_a_different_recorded_pair()
    {
        StageCall call = Call(Wrapper.ClaudeCode, Wrapper.OpenCode, Wrapper.Codex) with
        {
            WithoutSubagents = new HashSet<Wrapper> { Wrapper.ClaudeCode },
        };

        StageReportResult report = await SaveAsync(
            call,
            [
                .. Runs(Wrapper.ClaudeCode, passed: 4),
                .. Runs(Wrapper.OpenCode, passed: 3),
                .. Runs(Wrapper.Codex, passed: 2),
            ]);

        Assert.Equal(new Pair(Wrapper.OpenCode, Wrapper.Codex), report.Best);
        Assert.Equal(new Pair(Wrapper.ClaudeCode, Wrapper.OpenCode), report.BestIgnoringSubagents);
        Assert.Contains("Two best for the second stage: opencode, codex", report.Markdown, StringComparison.Ordinal);
        Assert.Contains(IgnoringLine + "claude, opencode", report.Markdown, StringComparison.Ordinal);
        Assert.Contains(
            "Known to lack subagents, so not among the two best: claude.",
            report.Markdown,
            StringComparison.Ordinal);
        Assert.Equal("claude\n", ReadRecord(StageRecords.WinnerFile));
        Assert.Equal("opencode\ncodex\n", ReadRecord(StageRecords.TwoBestFile));
    }

    [Fact]
    public void Assert_the_two_best_without_the_subagent_condition_are_shown_when_they_are_the_same_pair()
    {
        StageReportResult report = Write(
            Call(Wrapper.OpenCode, Wrapper.Codex, Wrapper.Pi),
            [.. Runs(Wrapper.OpenCode, passed: 4), .. Runs(Wrapper.Codex, passed: 3), .. Runs(Wrapper.Pi, passed: 2)]);

        Assert.Equal(new Pair(Wrapper.OpenCode, Wrapper.Codex), report.Best);
        Assert.Equal(report.Best, report.BestIgnoringSubagents);
        Assert.Contains("Two best for the second stage: opencode, codex", report.Markdown, StringComparison.Ordinal);
        Assert.Contains(IgnoringLine + "opencode, codex", report.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("Known to lack subagents", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_recorded_pair_of_none_still_shows_the_pair_without_the_subagent_condition()
    {
        StageReportResult report = Write(
            Call(Wrapper.OpenCode, Wrapper.Codex, Wrapper.Pi) with
            {
                WithoutSubagents = new HashSet<Wrapper> { Wrapper.Codex },
            },
            [.. Runs(Wrapper.OpenCode, passed: 4), .. Runs(Wrapper.Codex, passed: 3), .. Runs(Wrapper.Pi, passed: 0)]);

        NoPair recorded = Assert.IsType<NoPair>(report.Best);
        Assert.Equal(new Pair(Wrapper.OpenCode, Wrapper.Codex), report.BestIgnoringSubagents);
        Assert.Contains(
            $"Two best for the second stage: none, because {recorded.Why}",
            report.Markdown,
            StringComparison.Ordinal);
        Assert.Contains(IgnoringLine + "opencode, codex", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_fewer_than_two_passing_wrappers_show_no_pair_without_the_subagent_condition_too()
    {
        StageReportResult report = Write(
            Call(Wrapper.OpenCode, Wrapper.Codex),
            [.. Runs(Wrapper.OpenCode, passed: 4), .. Runs(Wrapper.Codex, passed: 0)]);

        NoPair ignoring = Assert.IsType<NoPair>(report.BestIgnoringSubagents);
        Assert.Equal("fewer than two wrappers have a passed run.", ignoring.Why);
        Assert.Contains(IgnoringLine + "none, because " + ignoring.Why, report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_wrapper_known_to_lack_subagents_is_named_even_without_a_winner()
    {
        StageCall call = Call(Wrapper.OpenCode, Wrapper.Codex) with
        {
            WithoutSubagents = new HashSet<Wrapper> { Wrapper.Codex },
        };

        StageReportResult report = Write(
            call,
            [.. Runs(Wrapper.OpenCode, passed: 4), .. Runs(Wrapper.Codex, passed: 3).SkipLast(1)]);

        Assert.IsType<NoWinner>(report.Winner);
        Assert.Contains(
            "Known to lack subagents, so not among the two best: codex.",
            report.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_no_winner_shows_no_pair_without_the_subagent_condition_either()
    {
        StageReportResult report = Write(
            Call(Wrapper.OpenCode, Wrapper.Codex),
            [.. Runs(Wrapper.OpenCode, passed: 4), .. Runs(Wrapper.Codex, passed: 3).SkipLast(1)]);

        Assert.IsType<NoWinner>(report.Winner);
        NoPair ignoring = Assert.IsType<NoPair>(report.BestIgnoringSubagents);
        Assert.Equal("a named wrapper lacks a current result for a named model and ticket.", ignoring.Why);
        Assert.Contains(IgnoringLine + "none, because " + ignoring.Why, report.Markdown, StringComparison.Ordinal);
    }

    private async Task<StageReportResult> SaveAsync(StageCall call, IReadOnlyList<RunResult> results)
    {
        StageReportResult report = Write(call, results);
        await new StageRecords(_results.Path).SaveAsync(report);
        return report;
    }

    private string ReadRecord(string file) => File.ReadAllText(Path.Combine(_results.Path, file));
}
