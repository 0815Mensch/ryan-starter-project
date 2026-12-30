using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ReportTests
{
    [Fact]
    public async Task Assert_the_number_of_review_subagents_is_stored_and_shown()
    {
        using MockReviewedRun run = new MockReviewedRun
        {
            Setup = "haiku@low+skills-continuous",
            SubagentPrompts =
            [
                "Read .claude/skills/review-pass/SKILL.md and follow it. Kind: spec.",
                "Find where the late fee is counted.",
                "Read .claude/skills/review-pass/SKILL.md and follow it. Kind: combined.",
            ],
        };

        await run.RunToResultAsync();

        Assert.True(ResultStore.TryRead(run.RunFolder, out RunResult? stored));
        Assert.Equal(["spec", "combined"], stored.ReviewKinds);
        RunResult second = Passed with { Setup = stored.Setup, Repeat = 2, ReviewKinds = stored.ReviewKinds };
        RunResult first = second with { Repeat = 1, ReviewKinds = Enumerable.Repeat("code", 5).ToArray() };
        string report = Write(Passed, second, first);
        Assert.Equal(["none", "5, 2"], ReportColumns.Read(report, "Reviews"));
    }

    [Fact]
    public async Task Assert_the_report_shows_reviews_and_total_tokens_per_method()
    {
        using MockReviewedRun handoff = new MockReviewedRun("Verdict: Clean")
        {
            Setup = "haiku@low+skills",
            FirstReply = "REVIEW spec; specs/fee/spec.md; none",
            LaterReplies = new Queue<string>(["READY"]),
        };
        using MockReviewedRun continuous = new MockReviewedRun
        {
            Setup = "haiku@low+skills-continuous",
            SubagentPrompts = ["Read .claude/skills/review-pass/SKILL.md and follow it. Kind: spec."],
        };

        RunResult[] results = [await handoff.RunToResultAsync(), await continuous.RunToResultAsync()];

        string report = Write(
        [
            Passed,
            .. results.Select(result => Passed with
            {
                Setup = result.Setup,
                ReviewKinds = result.ReviewKinds,
                Usage = result.Usage,
            }),
        ]);
        Assert.Equal(["none", "handoff", "continuous"], ReportColumns.Read(report, "Review method"));
        Assert.Equal(["none", "1", "1"], ReportColumns.Read(report, "Reviews"));
        Assert.Equal(["writer", "reviewer", "whole run", "writer", "whole run"], ReadTokens(report, "Role"));
        Assert.Equal(["20", "10", "30", "10", "10"], ReadTokens(report, "Output"));
    }

    [Fact]
    public void Assert_the_report_shows_passed_but_not_followed_apart()
    {
        RunResult followed = Passed with { Setup = "haiku@low+skills", WorkflowFollowed = true };
        RunResult skipped = followed with { Repeat = 2, WorkflowFollowed = false };
        RunResult failed = skipped with { Repeat = 3, IsPassed = false, Reason = FailReason.TurnCap };

        string report = Write(Passed, followed, skipped, failed);

        Assert.Equal(["1 of 1", "2 of 3"], ReportColumns.Read(report, "Passed"));
        Assert.Equal(["none", "1"], ReportColumns.Read(report, "Passed, not followed"));
    }

    private static string[] ReadTokens(string report, string header) =>
        [.. ReportColumns.Read(report, header).TakeLast(5)];
}
