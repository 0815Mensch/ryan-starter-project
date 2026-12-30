using ModelBench.Running;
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
        Assert.Equal(2, stored.Reviews);
        RunResult second = Passed with { Setup = stored.Setup, Repeat = 2, Reviews = stored.Reviews };
        string report = Write(Passed, second, second with { Repeat = 1, Reviews = 5 });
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
                Reviews = result.Reviews,
                Usage = result.Usage,
            }),
        ]);
        Assert.Equal(["none", "handoff", "continuous"], ReportColumns.Read(report, "Review method"));
        Assert.Equal(["none", "1", "1"], ReportColumns.Read(report, "Reviews"));
        Assert.Equal(["writer", "reviewer", "whole run", "writer", "whole run"], ReadTokens(report, "Role"));
        Assert.Equal(["20", "10", "30", "10", "10"], ReadTokens(report, "Output"));
    }

    private static string[] ReadTokens(string report, string header) =>
        [.. ReportColumns.Read(report, header).TakeLast(5)];
}
