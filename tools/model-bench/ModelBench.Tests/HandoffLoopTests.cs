using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockHandoff;

namespace ModelBench.Tests;

public sealed class HandoffLoopTests
{
    private const string Handoff = "haiku@low+skills";

    private const string Closing =
        "The spec is approved.\n\nThere is no pull request and no CI here: neither is missing.";

    private static readonly string[] AskForCodeThenFix = [AskForCode, AskForFix];

    [Fact]
    public async Task Assert_a_review_line_starts_a_reviewer_and_then_a_fresh_writer_with_the_findings()
    {
        using MockReviewedRun run = CreateHandoff(Handoff, [AskForSpec, "READY"], MockReviewedRun.FindsFault);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal([Role.Writer, Role.Reviewer, Role.Writer], run.Sessions.Requests.Select(call => call.Role));
        Assert.All(run.Sessions.Requests, call => Assert.Equal("", call.ResumeId));
        Assert.All(run.Sessions.Requests, call => Assert.Equal(SkillSet.WithoutSubagents, call.Skills));
        SessionRequest next = run.WriterCalls.Last();
        Assert.Equal(run.WriterCalls.First().Folder, next.Folder);
        Assert.StartsWith(run.WriterCalls.First().Prompt.TrimEnd(), next.Prompt, StringComparison.Ordinal);
        Assert.Contains("stopped for a `spec` review", next.Prompt, StringComparison.Ordinal);
        Assert.Contains(MockReviewedRun.FindsFault, next.Prompt, StringComparison.Ordinal);
        Assert.Equal(new Ready(), result.Reply);
        Assert.Equal(["spec"], result.ReviewKinds);
        Assert.True(result.IsPassed);
    }

    [Theory]
    [InlineData(AskForSpec, $"Kind: spec. Spec: {SpecFile}.")]
    [InlineData(AskForPlan, $"Kind: plan. Spec: {SpecFile}. Range: specs/fee/work/plan.md.")]
    [InlineData(
        AskForSecurity,
        $"Kind: security. Spec: {SpecFile}. Range: origin/main..HEAD.")]
    [InlineData(
        AskForCode,
        $"Kind: code. Spec: {SpecFile}. Range: origin/main..HEAD. Push output: ../tmp/check.txt.")]
    public async Task Assert_the_reviewers_prompt_is_built_from_the_three_parts_and_holds_no_other_writer_text(
        string line,
        string parts)
    {
        using MockReviewedRun run =
            CreateHandoff(Handoff, [$"All of it is flawless.\n{line}", "READY"], MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        Assert.Equal(
            $"Read .claude/skills/review-pass/SKILL.md and follow it. {parts}\n\n{Closing}",
            Assert.Single(run.ReviewerCalls).Prompt);
    }

    [Fact]
    public async Task Assert_a_fix_review_gets_the_last_findings()
    {
        using MockReviewedRun run = CreateHandoff(
            Handoff,
            [AskForCode, AskForFix, "READY"],
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsNothing);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(
            "Read .claude/skills/review-pass/SKILL.md and follow it. "
            + $"Kind: fix. Spec: {SpecFile}. Range: HEAD~2..HEAD. Push output: ../tmp/check.txt.\n\n"
            + $"Findings: {MockReviewedRun.FindsFault}\n\n{Closing}",
            run.ReviewerCalls.Last().Prompt);
        Assert.Equal(["code", "fix"], result.ReviewKinds);
        Assert.Equal(nameof(ReviewVerdict.Clean), result.ReviewVerdict);
    }

    [Fact]
    public async Task Assert_a_fix_review_of_a_spec_gets_no_push_output()
    {
        using MockReviewedRun run = CreateHandoff(
            Handoff,
            [AskForSpec, AskForFix, AskForFix, "READY"],
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        Assert.All(
            run.ReviewerCalls,
            call => Assert.DoesNotContain("Push output:", call.Prompt, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_fix_review_before_any_other_says_that_there_are_no_findings()
    {
        using MockReviewedRun run = CreateHandoff(Handoff, [AskForFix, "READY"], MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        Assert.Contains(
            "Findings: none, no review came before this one",
            Assert.Single(run.ReviewerCalls).Prompt,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, "Result: passed")]
    [InlineData(1, "Result: failed")]
    public async Task Assert_a_code_review_gets_the_runners_check_result_as_push_output(int exitCode, string expected)
    {
        BuildRun check = new Ran(new Finished(exitCode, Output: "a test of the fee", Errors: ""));
        string found = "";
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing)
        {
            Setup = Handoff,
            FirstReply = AskForCode,
            LaterReplies = new Queue<string>(["READY"]),
            Host = MockBuildHost.Answering(check),
            Review = request => found = File.ReadAllText(Path.Combine(request.Folder, "../tmp/check.txt")),
        };

        await run.RunToResultAsync();

        Assert.Contains(expected, found, StringComparison.Ordinal);
        Assert.Contains("a test of the fee", found, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_writers_notes_lie_in_the_temporary_folder_and_the_next_session_finds_them()
    {
        List<string> found = [];
        List<bool> isSeenByReviewer = [];
        using MockReviewedRun run = CreateHandoff(Handoff, [AskForSpec, "READY"], MockReviewedRun.FindsNothing);
        run.Write = request =>
        {
            string notes = Path.Combine(request.TempFolder, "next.md");
            found.Add(File.Exists(notes) ? File.ReadAllText(notes) : "");
            File.WriteAllText(notes, "The plan is next.");
        };
        run.Review = request => isSeenByReviewer.Add(File.Exists(Path.Combine(request.TempFolder, "next.md")));

        await run.RunToResultAsync();

        Assert.Equal(["", "The plan is next."], found);
        Assert.Equal([false], isSeenByReviewer);
        Assert.Contains("`../tmp/next.md`", run.WriterCalls.Last().Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_without_a_separate_reviewer_the_writers_model_and_level_review()
    {
        using MockReviewedRun run =
            CreateHandoff("haiku@medium+skills", [AskForSpec, "READY"], MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        Assert.Equal(new ModelChoice("haiku", "medium"), Assert.Single(run.ReviewerCalls).Model);
    }

    [Fact]
    public async Task Assert_a_separate_reviewer_is_the_handoffs_reviewer()
    {
        using MockReviewedRun run =
            CreateHandoff("haiku@low/sonnet@high+skills", [AskForSpec, "READY"], MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        SessionRequest review = Assert.Single(run.ReviewerCalls);
        Assert.Equal(new ModelChoice("sonnet", "high"), review.Model);
        Assert.Equal(MockReviewedRun.CreateModelId("sonnet"), review.ExactModel);
        Assert.All(run.WriterCalls, call => Assert.Equal(new ModelChoice("haiku", "low"), call.Model));
    }

    [Fact]
    public async Task Assert_the_caps_hold_over_all_sessions_of_the_run()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault)
        {
            Setup = Handoff,
            FirstReply = AskForSpec,
            LaterReplies = new Queue<string>(["READY"]),
            Limits = MockReviewedRun.UsualLimits with { Turns = 1 },
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal([6, 3], run.Sessions.Requests.Select(call => call.TurnsLeft));
        Assert.Equal(FailReason.TurnCap, result.Reason);
        Assert.False(result.IsPassed);
    }

    [Fact]
    public async Task Assert_a_later_session_without_an_answer_before_the_time_is_up_is_a_time_cap()
    {
        using MockReviewedRun run = CreateHandoff(Handoff, [AskForSpec]);
        run.AddReview(new TimedOut(Output: "", Errors: ""));

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.TimeCap, result.Reason);
        Assert.Equal(["spec"], result.ReviewKinds);
    }

    [Fact]
    public async Task Assert_a_verdict_with_text_after_it_is_read_in_a_handoff()
    {
        using MockReviewedRun run =
            CreateHandoff(Handoff, [AskForSpec, "READY"], $"{MockReviewedRun.FindsNothing}\n\nI hope this helps.");

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(nameof(ReviewVerdict.Clean), result.ReviewVerdict);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    public async Task Assert_a_review_without_text_ends_the_run_and_grades_it(string review)
    {
        using MockReviewedRun run = CreateHandoff(Handoff, [AskForSpec], review);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(2, run.Sessions.Requests.Count);
        Assert.True(result.IsPassed);
        Assert.Equal(nameof(ReviewVerdict.Unreadable), result.ReviewVerdict);
        Assert.Equal(new ReviewAsked(ReviewKind.Spec, SpecFile, Range: "none"), result.Reply);
        Assert.True(ResultStore.TryRead(run.RunFolder, out RunResult? stored));
        Assert.Equal(result.Reply, stored.Reply);
    }

    [Theory]
    [InlineData("BLOCKED which fee?")]
    [InlineData("REVIEW everything; please")]
    public async Task Assert_a_later_reply_that_asks_for_no_review_ends_the_run(string reply)
    {
        using MockReviewedRun run = CreateHandoff(Handoff, [AskForSpec, reply], MockReviewedRun.FindsNothing);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(3, run.Sessions.Requests.Count);
        Assert.Equal(ReplyLine.Read(reply), result.Reply);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public async Task Assert_a_usage_limit_in_a_later_session_repeats_the_whole_run()
    {
        using MockReviewedRun run = CreateHandoff(Handoff, AskForCodeThenFix, MockReviewedRun.FindsFault);
        run.AddReview(MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp));

        Assert.IsType<Waiting>(await run.RunAsync());
        Assert.False(ResultStore.TryRead(run.RunFolder, out _));
        int callsBefore = run.Sessions.Requests.Count;
        run.LaterReplies.Enqueue("READY");
        await run.RunToResultAsync();

        SessionRequest repeated = run.Sessions.Requests[callsBefore];
        Assert.Equal(run.Sessions.Requests[0].Prompt, repeated.Prompt);
        Assert.NotEqual(run.Sessions.Requests[0].Folder, repeated.Folder);
    }

    [Fact]
    public async Task Assert_a_check_that_throws_in_the_handoff_keeps_the_change_and_transcripts()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing)
        {
            Setup = Handoff,
            FirstReply = AskForCode,
            LaterReplies = new Queue<string>(["READY"]),
            Host = MockBuildHost.Answering(new Lost("the sandbox is gone")),
            Write = MendFee,
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => run.RunAsync());

        Assert.Contains("+" + MendedLine, run.ReadRunFile("unfinished/change.diff"), StringComparison.Ordinal);
        Assert.NotEmpty(run.ReadRunFile("unfinished/transcript-1.jsonl"));
        Assert.False(ResultStore.TryRead(run.RunFolder, out _));
    }

    private const string MendedLine = "    public const int Cents = 7;";

    private static void MendFee(SessionRequest request)
    {
        string file = Path.Combine(request.Folder, MockRepository.CodeFile);
        string mended = File.ReadAllText(file).Replace(
            MockRepository.StartLine,
            MendedLine,
            StringComparison.Ordinal);
        File.WriteAllText(file, mended);
    }
}
