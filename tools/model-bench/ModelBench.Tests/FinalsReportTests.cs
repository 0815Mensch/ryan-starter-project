using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using static ModelBench.Tests.StageReportFixtures;

namespace ModelBench.Tests;

public sealed class FinalsReportTests
{
    private const int FullScore = 5;

    private static readonly ModelChoice Qwen = ModelChoice.Parse("qwen3:8b");

    [Fact]
    public void Assert_the_finals_report_puts_handoff_and_continuous_side_by_side()
    {
        FinalsStanding standing = Standing(
            [Oss],
            [
                .. Ran(Oss, ReviewMethod.Handoff, passed: 11),
                .. Ran(Oss, ReviewMethod.Continuous, passed: 10),
            ]);

        string report = FinalsReport.Write(standing).Markdown;

        Assert.Contains("## claude with gpt-oss:20b@nothink", report, StringComparison.Ordinal);
        Assert.Contains("| Figure | Handoff | Continuous |", report, StringComparison.Ordinal);
        Assert.Contains("| Passed | 11 of 12 | 10 of 12 |", report, StringComparison.Ordinal);
        Assert.Contains("| Passed, not followed | 0 | 0 |", report, StringComparison.Ordinal);
        Assert.Contains("| Turns | 60 | 60 |", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_finals_report_says_what_each_screen_ticket_tests()
    {
        string report = FinalsReport.Write(Standing([Oss], [])).Markdown;

        Assert.Contains(TicketNotes.List() + "\n\n## Screen order", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_finals_report_names_the_first_two_with_subagents_too()
    {
        FinalsStanding standing = new FinalsStanding(
            [Oss],
            StageReport.Order(
            [
                new WrapperRuns(Wrapper.Codex, [.. Runs(Wrapper.Codex, passed: 4)]),
                new WrapperRuns(Wrapper.OpenCode, [.. Runs(Wrapper.OpenCode, passed: 3)]),
                new WrapperRuns(Wrapper.Pi, [.. Runs(Wrapper.Pi, passed: 1)]),
            ]),
            [Wrapper.Codex, Wrapper.OpenCode],
            [])
        {
            WithoutSubagents = new HashSet<Wrapper> { Wrapper.Codex },
        };

        string report = FinalsReport.Write(standing).Markdown;

        Assert.Contains("1. codex: 4 of 4 counted", report, StringComparison.Ordinal);
        Assert.Contains("Finalists: codex, opencode.", report, StringComparison.Ordinal);
        Assert.Contains("can have subagents: opencode, pi.", report, StringComparison.Ordinal);
        Assert.Contains("not tried for a wrapper that is no finalist", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_each_model_and_context_size_gets_its_own_conclusion()
    {
        FinalsStanding standing = Standing(
            [Oss, Qwen],
            [
                .. Ran(Oss, ReviewMethod.Handoff, passed: 11),
                .. Ran(Oss, ReviewMethod.Continuous, passed: 12),
                .. Ran(Qwen, ReviewMethod.Handoff, passed: 9),
                .. Ran(Qwen, ReviewMethod.Continuous, passed: 12),
            ]);

        string report = FinalsReport.Write(standing).Markdown;

        Assert.Contains(
            "- gpt-oss:20b@nothink, context of 32768 tokens: handoff is as good as continuous",
            report,
            StringComparison.Ordinal);
        Assert.Contains(
            "- qwen3:8b@nothink, context of 8192 tokens: handoff is not as good as continuous",
            report,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_an_unscored_passed_run_gives_no_conclusion()
    {
        FinalsStanding standing = Standing(
            [Oss],
            [
                .. Ran(Oss, ReviewMethod.Handoff, passed: 12),
                .. Ran(Oss, ReviewMethod.Continuous, passed: 12),
            ]);

        string report = FinalsReport.Write(standing with { Scores = [.. standing.Scores.Skip(1)] }).Markdown;

        Assert.Contains("no conclusion, because a passed run is not scored", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_finals_without_a_counted_run_name_no_winner()
    {
        FinalsStanding standing = Standing(
            [Oss],
            [
                .. Ran(Oss, ReviewMethod.Handoff, passed: 0),
                .. Ran(Oss, ReviewMethod.Continuous, passed: 12),
            ]);

        FinalsReportResult report = FinalsReport.Write(standing);

        Assert.IsType<NoWinner>(report.Winner);
        Assert.Contains("Winner: none, because no run counted.", report.Markdown, StringComparison.Ordinal);
    }

    private static FinalsStanding Standing(IReadOnlyList<ModelChoice> models, IReadOnlyList<RunResult> runs) =>
        new FinalsStanding(
            models,
            [new WrapperRuns(Wrapper.ClaudeCode, [.. Runs(Wrapper.ClaudeCode, passed: 4)])],
            [Wrapper.ClaudeCode],
            runs)
        {
            Scores = [.. runs.Where(run => run.IsPassed).Select(Scored)],
            ContextSizes = new Dictionary<ModelChoice, int> { [Oss] = 32_768, [Qwen] = 8192 },
        };

    private static IEnumerable<RunResult> Ran(ModelChoice model, ReviewMethod method, int passed)
    {
        string setup = StageCall.CreateSetup(model, Wrapper.ClaudeCode, method).FolderName;
        int[] repeats = [1, 2, 3];
        return repeats
            .SelectMany(repeat => ScreenTickets.Names.Select(ticket => (ticket, repeat)))
            .Select((run, index) => Template with
            {
                Ticket = run.ticket,
                Repeat = run.repeat,
                Setup = setup,
                IsPassed = index < passed,
                WorkflowFollowed = index < passed,
            });
    }

    private static RunScore Scored(RunResult run)
    {
        Score score = new Score(
            Ticket: run.Ticket,
            TicketHash: "ticket",
            SpecHash: "spec",
            DiffHash: "diff",
            ReferenceHash: "reference",
            RubricHash: "rubric",
            FrameHash: "frame",
            JudgeModel: "judge",
            JudgeEffort: "high",
            JudgeSession: "session",
            Points: FullScore);
        return new RunScore(Run: run, Change: score, Reference: score);
    }
}
