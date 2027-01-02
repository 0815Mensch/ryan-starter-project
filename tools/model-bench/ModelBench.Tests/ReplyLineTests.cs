using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class ReplyLineTests
{
    [Theory]
    [InlineData("READY")]
    [InlineData("All mended.\n\nREADY\n")]
    [InlineData("**READY**")]
    [InlineData("`READY`.")]
    [InlineData("Ready.")]
    [InlineData("ready.")]
    [InlineData("✅ READY")]
    [InlineData("> READY")]
    [InlineData("Status: READY")]
    [InlineData("**Final reply:** READY")]
    [InlineData("The work is READY.")]
    [InlineData("I'm READY!")]
    [InlineData("Everything is committed. READY")]
    [InlineData("READY - all tests pass")]
    [InlineData("READY - 2 tests fail")]
    [InlineData("READY (nothing is left)")]
    [InlineData("READY\n```")]
    [InlineData("READY\nThe shelf is mended.")]
    [InlineData("READY\nThe reminder is sent unless the book is back.")]
    [InlineData("READY\nNo new dependencies.")]
    [InlineData("READY\nNot changed: the API.")]
    [InlineData("READY\nIf the file is missing, it is made.")]
    [InlineData("Blocked by a missing tool at first, now solved.\n\nREADY")]
    public void Assert_a_reply_that_says_READY_is_ready(string finalText) =>
        Assert.Equal(new Ready(), ReplyLine.Read(finalText));

    [Theory]
    [InlineData("BLOCKED the fee of a lost tool", "the fee of a lost tool")]
    [InlineData("I stopped.\nBLOCKED: which fee?\n", "which fee?")]
    [InlineData("**BLOCKED** which fee?", "which fee?")]
    [InlineData("`BLOCKED which fee?`", "which fee?")]
    [InlineData("BLOCKED", "")]
    [InlineData("Blocked: which fee?", "which fee?")]
    [InlineData("blocked by the missing fee", "by the missing fee")]
    [InlineData("Status: BLOCKED - which fee?", "which fee?")]
    [InlineData("BLOCKED which fee?\nThe spec names two.", "which fee?")]
    public void Assert_a_reply_that_says_BLOCKED_is_blocked_with_its_text(string finalText, string what) =>
        Assert.Equal(new Blocked(what), ReplyLine.Read(finalText));

    [Theory]
    [InlineData("REVIEW code; specs/fee/spec.md; origin/main..HEAD")]
    [InlineData("Committed.\n\nREVIEW code; specs/fee/spec.md; origin/main..HEAD\n")]
    [InlineData("**REVIEW code; specs/fee/spec.md; origin/main..HEAD**")]
    [InlineData("`REVIEW code;specs/fee/spec.md;origin/main..HEAD`")]
    [InlineData("REVIEW: code; `specs/fee/spec.md`; `origin/main..HEAD`")]
    [InlineData("Review Code; specs/fee/spec.md; origin/main..HEAD")]
    [InlineData("REVIEW <code>; <specs/fee/spec.md>; <origin/main..HEAD>")]
    [InlineData("REVIEW code review, specs/fee/spec.md, origin/main..HEAD.")]
    [InlineData("REVIEW code | specs/fee/spec.md | origin/main..HEAD")]
    [InlineData("REVIEW code; specs/fee/spec.md; origin/main..HEAD, and the work is good")]
    [InlineData("REVIEW code; specs/fee/spec.md; origin/main..HEAD\nI wait for it.")]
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
    [InlineData("REVIEW code; specs/fee/spec.md; HEAD~1 HEAD")]
    [InlineData("REVIEW code; specs/fee/spec.md; HEAD~1..HEAD, READY")]
    [InlineData("Review code, tests, docs")]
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
    [InlineData("READY", '.', "x")]
    [InlineData("READY", ' ', "-x")]
    [InlineData("REVIEW code; specs/fee/spec.md; ", '.', " x")]
    public async Task Assert_a_very_long_last_line_is_read_at_once(string start, char repeated, string end)
    {
        string line = start + new string(repeated, 1_000_000) + end;

        await Task.Run(() => ReplyLine.Read(line), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Done.")]
    [InlineData("ALREADY")]
    [InlineData("READY for a review")]
    [InlineData("Not READY")]
    [InlineData("READY or BLOCKED")]
    [InlineData("READY / BLOCKED")]
    [InlineData("`READY`, `BLOCKED <what you need>`")]
    [InlineData("READY once the tests pass")]
    [InlineData("READY, but only once the tests pass")]
    [InlineData("READY - not yet, two tests fail")]
    [InlineData("READY - not ready")]
    [InlineData("READY (after the review)")]
    [InlineData("READY, but not done yet")]
    [InlineData("READY. Actually no.")]
    [InlineData("READY. I am not done yet.")]
    [InlineData("READY\nActually no, the tests still fail.")]
    [InlineData("READY\nActually, no.")]
    [InlineData("READY\nI am not ready.")]
    [InlineData("READY\nI am not done yet.")]
    [InlineData("READY\nBLOCKED which fee?")]
    [InlineData("BLOCKED which fee?\nREADY")]
    [InlineData("REVIEW code; specs/fee/spec.md; origin/main..HEAD\nREADY")]
    [InlineData("READY?")]
    [InlineData("!READY")]
    [InlineData("Almost: READY")]
    [InlineData("Ready-made parts are used.")]
    [InlineData("BLOCKED: none")]
    [InlineData("Blocked calls were counted.")]
    [InlineData("Nothing is BLOCKED")]
    [InlineData("BLOCKEDNESS")]
    public void Assert_a_reply_that_says_none_or_two_or_takes_it_back_is_unreadable(string finalText) =>
        Assert.Equal(new Unreadable(), ReplyLine.Read(finalText));
}
