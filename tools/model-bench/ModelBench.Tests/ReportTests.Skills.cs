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
            Setup = "haiku@low+skills",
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
        Assert.Equal(["none", "5, 2"], ReportColumns.Read(report, "Review subagents"));
    }
}
