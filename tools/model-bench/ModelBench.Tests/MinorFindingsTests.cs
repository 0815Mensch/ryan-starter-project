using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockHandoff;

namespace ModelBench.Tests;

public sealed class MinorFindingsTests
{
    private const string AskForMinorFix = "Fix the Minor findings. No further review follows.";

    [Fact]
    public async Task Assert_minor_findings_of_a_clean_review_go_back_once_and_no_review_follows()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsSomethingSmall);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal([Role.Writer, Role.Reviewer, Role.Writer], run.Sessions.Requests.Select(call => call.Role));
        SessionRequest fix = run.WriterCalls.Last();
        Assert.Equal(MockReviewedRun.WriterSession, fix.ResumeId);
        Assert.Contains(MockReviewedRun.FindsSomethingSmall, fix.Prompt, StringComparison.Ordinal);
        Assert.Contains(AskForMinorFix, fix.Prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Critical and Important", fix.Prompt, StringComparison.Ordinal);
        Assert.Equal(1, result.ReviewRounds);
        Assert.Equal(nameof(ReviewVerdict.Clean), result.ReviewVerdict);
        Assert.Empty(result.Flags);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public async Task Assert_a_finding_that_was_not_read_goes_back_as_a_minor_one()
    {
        const string findings = "Findings:\n- Fee.cs:3: a short name\n\nVerdict: Clean";
        using MockReviewedRun run = new MockReviewedRun(findings);

        await run.RunToResultAsync();

        Assert.Equal([Role.Writer, Role.Reviewer, Role.Writer], run.Sessions.Requests.Select(call => call.Role));
        Assert.Contains(findings, run.WriterCalls.Last().Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_minor_findings_also_go_back_after_the_last_allowed_review()
    {
        using MockReviewedRun run = new MockReviewedRun(
        [
            .. Enumerable.Repeat(MockReviewedRun.FindsFault, ReviewLoop.UsualMaxReviews - 1),
            MockReviewedRun.FindsSomethingSmall,
        ]);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(ReviewLoop.UsualMaxReviews, run.ReviewerCalls.Count());
        Assert.Equal(ReviewLoop.UsualMaxReviews + 1, run.WriterCalls.Count());
        Assert.Contains(AskForMinorFix, run.WriterCalls.Last().Prompt, StringComparison.Ordinal);
        Assert.Equal(nameof(ReviewVerdict.Clean), result.ReviewVerdict);
    }

    [Fact]
    public async Task Assert_the_minor_fix_has_only_what_is_left_of_the_writers_limits()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsSomethingSmall)
        {
            Limits = MockReviewedRun.UsualLimits with { Turns = MockReviewedRun.TurnsOfACall },
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Single(run.WriterCalls);
        Assert.Equal(FailReason.TurnCap, result.Reason);
    }

    [Fact]
    public async Task Assert_minor_findings_without_a_readable_verdict_get_no_fix()
    {
        using MockReviewedRun run = new MockReviewedRun("- Minor: src/Toolshed/Fee.cs:4: The name is unclear.");

        RunResult result = await run.RunToResultAsync();

        Assert.Single(run.WriterCalls);
        Assert.Equal(nameof(ReviewVerdict.Unreadable), result.ReviewVerdict);
    }

    [Theory]
    [InlineData("- Minor: none")]
    [InlineData("Minor findings: none.")]
    [InlineData("**Minor:** (None)")]
    [InlineData("Minor findings:\n- none")]
    [InlineData("**Minor:**\n\n- None.")]
    public async Task Assert_a_minor_line_that_says_none_starts_no_session(string line)
    {
        using MockReviewedRun run = new MockReviewedRun($"Findings:\n{line}\n\nVerdict: Clean");

        await run.RunToResultAsync();

        Assert.Single(run.WriterCalls);
    }

    [Theory]
    [InlineData("- Minor: none of the callers checks the fee.")]
    [InlineData("### Minor\n- The name is unclear.")]
    public async Task Assert_a_minor_finding_in_any_form_is_fixed(string finding)
    {
        using MockReviewedRun run = new MockReviewedRun($"Findings:\n{finding}\n\nVerdict: Clean");

        await run.RunToResultAsync();

        Assert.Equal(2, run.WriterCalls.Count());
    }

    [Fact]
    public async Task Assert_the_next_writer_gets_the_minor_findings_and_no_review_follows()
    {
        using MockReviewedRun run =
            CreateHandoff("haiku@low+skills", [AskForCode, "READY"], MockReviewedRun.FindsSomethingSmall);

        await run.RunToResultAsync();

        Assert.Equal([Role.Writer, Role.Reviewer, Role.Writer], run.Sessions.Requests.Select(call => call.Role));
        Assert.Contains(
            MockReviewedRun.FindsSomethingSmall,
            run.WriterCalls.Last().Prompt,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_reference_gets_the_minor_findings_of_the_fourth_review()
    {
        using MockReference reference = new MockReference
        {
            EarlierReviews = new Queue<string>(
                Enumerable.Repeat(MockReviewedRun.FindsFault, ReviewLoop.ReferenceMaxReviews - 1)),
            Review = MockReviewedRun.FindsSomethingSmall,
        };

        await reference.CreateOrDeleteAsync();

        SessionRequest[] writers =
            [.. reference.Sessions.Requests.Where(call => call.Role == Role.Writer)];
        Assert.Equal(ReviewLoop.ReferenceMaxReviews + 1, writers.Length);
        Assert.Contains(AskForMinorFix, writers[^1].Prompt, StringComparison.Ordinal);
        Assert.True(File.Exists(reference.ReferenceFile));
    }
}
