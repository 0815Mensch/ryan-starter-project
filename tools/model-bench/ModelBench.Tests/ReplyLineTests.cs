using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class ReplyLineTests
{
    [Theory]
    [InlineData("READY")]
    [InlineData("All mended.\n\nREADY\n")]
    [InlineData("**READY**")]
    [InlineData("`READY`.")]
    public void Assert_a_last_line_of_READY_is_ready(string finalText) =>
        Assert.Equal(new Ready(), ReplyLine.Read(finalText));

    [Theory]
    [InlineData("BLOCKED the fee of a lost tool", "the fee of a lost tool")]
    [InlineData("I stopped.\nBLOCKED: which fee?\n", "which fee?")]
    [InlineData("**BLOCKED** which fee?", "which fee?")]
    [InlineData("`BLOCKED which fee?`", "which fee?")]
    [InlineData("BLOCKED", "")]
    public void Assert_a_last_line_of_BLOCKED_is_blocked_with_its_text(string finalText, string what) =>
        Assert.Equal(new Blocked(what), ReplyLine.Read(finalText));

    [Theory]
    [InlineData("REVIEW code; specs/fee/spec.md; origin/main..HEAD")]
    [InlineData("Committed.\n\nREVIEW code; specs/fee/spec.md; origin/main..HEAD\n")]
    [InlineData("**REVIEW code; specs/fee/spec.md; origin/main..HEAD**")]
    [InlineData("`REVIEW code;specs/fee/spec.md;origin/main..HEAD`")]
    [InlineData("REVIEW: code; `specs/fee/spec.md`; `origin/main..HEAD`")]
    public void Assert_a_review_line_is_read_with_kind_spec_and_range(string finalText) =>
        Assert.Equal(
            new ReviewAsked(ReviewKind.Code, Spec: "specs/fee/spec.md", Range: "origin/main..HEAD"),
            ReplyLine.Read(finalText));

    [Theory]
    [InlineData("REVIEW docs; specs/fee/spec.md; origin/main..HEAD")]
    [InlineData("REVIEW 2; specs/fee/spec.md; origin/main..HEAD")]
    [InlineData("REVIEW specs/fee/spec.md; origin/main..HEAD")]
    [InlineData("REVIEW spec; specs/fee/spec.md")]
    [InlineData("REVIEW spec; /etc/passwd; none")]
    [InlineData("REVIEW spec; ../origin.git/HEAD; none")]
    [InlineData("REVIEW spec; specs/../../tmp/spec.md; none")]
    [InlineData(@"REVIEW spec; C:\fee\spec.md; none")]
    [InlineData("REVIEW spec; ~/spec.md; none")]
    [InlineData("REVIEW plan; specs/fee/spec.md; ../tmp/plan.md")]
    [InlineData("REVIEW code; specs/fee/spec.md; HEAD~1..HEAD, and the work is good")]
    [InlineData("REVIEW code; specs/fee/spec.md; origin/main..HEAD\nREADY to be reviewed")]
    public void Assert_an_unknown_kind_or_a_path_outside_is_unreadable(string finalText) =>
        Assert.Equal(new Unreadable(), ReplyLine.Read(finalText));

    [Fact]
    public void Assert_a_review_line_counts_only_in_a_handoff()
    {
        SessionOutcome asked = new Completed("REVIEW spec; specs/fee/spec.md; none");

        Assert.IsType<ReviewAsked>(ReplyLine.ReadFrom(asked, ReviewMethod.Handoff));
        Assert.IsType<Unreadable>(ReplyLine.ReadFrom(asked, ReviewMethod.Continuous));
    }

    [Theory]
    [InlineData("BLOCKED", ' ', "x")]
    [InlineData("BLOCKED x", ' ', "x")]
    [InlineData("READY", '*', "x")]
    [InlineData("REVIEW code; specs/fee/spec.md; ", '*', ";")]
    [InlineData("", '_', "READY")]
    public async Task Assert_a_very_long_last_line_is_read_at_once(string start, char repeated, string end)
    {
        string line = start + new string(repeated, 1_000_000) + end;

        await Task.Run(() => ReplyLine.Read(line), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Done.")]
    [InlineData("READY\nThe shelf is mended.")]
    [InlineData("ALREADY")]
    [InlineData("READY for a review")]
    [InlineData("Not READY")]
    [InlineData("ready")]
    [InlineData("BLOCKEDNESS")]
    public void Assert_any_other_last_line_is_unreadable(string finalText) =>
        Assert.Equal(new Unreadable(), ReplyLine.Read(finalText));
}
