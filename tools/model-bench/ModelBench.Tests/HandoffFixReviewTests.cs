using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockHandoff;

namespace ModelBench.Tests;

public sealed class HandoffFixReviewTests
{
    private const string Handoff = "haiku@low+skills";

    private const string FixLine = "// the fee is fixed";

    private const string Ready = "READY";

    private const string AskForCombined = $"REVIEW combined; {SpecFile}; origin/main..HEAD";

    private const string FindsFaultWithItsFix = $$"""
        Findings:
        - Important: {{MockRepository.CodeFile}}:5: The fee is wrong.
        ```diff
        --- {{MockRepository.CodeFile}}
         }
        +{{FixLine}}
        ```

        Verdict: Not clean
        """;

    [Theory]
    [InlineData(Ready)]
    [InlineData(AskForPlan)]
    public async Task Assert_a_fix_that_the_writer_asks_no_review_for_gets_one_from_the_runner(string reply)
    {
        List<string> reviewed = [];
        using MockReviewedRun run = CreateFixingHandoff(
            [AskForCode, reply, Ready],
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsNothing);
        run.Review = request => reviewed.Add(ReadCode(request));

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["code", "fix"], result.ReviewKinds);
        Assert.Equal(new Ready(), result.Reply);
        Assert.Equal(nameof(ReviewVerdict.Clean), result.ReviewVerdict);
        Assert.DoesNotContain(FixLine, reviewed[0], StringComparison.Ordinal);
        Assert.Contains(FixLine, reviewed[1], StringComparison.Ordinal);
        string prompt = run.ReviewerCalls.Last().Prompt;
        Assert.Contains($"Kind: fix. Spec: {SpecFile}. Range: HEAD~1..HEAD.", prompt, StringComparison.Ordinal);
        Assert.Contains($"Findings: {MockReviewedRun.FindsFault}", prompt, StringComparison.Ordinal);
        Assert.Contains("stopped for a `fix` review", run.WriterCalls.Last().Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_fix_that_is_the_reviewers_block_gets_no_review_and_counts_as_finished()
    {
        using MockReviewedRun run = CreateFixingHandoff([AskForCombined, Ready], FindsFaultWithItsFix);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["combined"], result.ReviewKinds);
        Assert.True(result.WorkflowFollowed);
    }

    [Fact]
    public async Task Assert_a_confirmed_fix_is_not_asked_for_again_after_a_later_review()
    {
        using MockReviewedRun run = CreateFixingHandoff(
            [AskForCode, AskForSecurity, Ready],
            FindsFaultWithItsFix,
            MockReviewedRun.FindsNothing);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["code", "security"], result.ReviewKinds);
    }

    [Fact]
    public async Task Assert_a_fix_with_one_line_more_than_the_reviewers_block_gets_a_review()
    {
        using MockReviewedRun run = CreateHandoff(
            Handoff,
            [AskForCombined, Ready, Ready],
            FindsFaultWithItsFix,
            MockReviewedRun.FindsNothing);
        Queue<string> appended = new Queue<string>(["", $"{FixLine}\n// and one more\n", ""]);
        run.Write = request =>
            File.AppendAllText(Path.Combine(request.Folder, MockRepository.CodeFile), appended.Dequeue());

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["combined", "fix"], result.ReviewKinds);
    }

    [Fact]
    public async Task Assert_the_next_writer_is_told_of_the_asked_review_that_did_not_run()
    {
        using MockReviewedRun run = CreateFixingHandoff(
            [AskForCode, AskForPlan, Ready],
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        Assert.EndsWith(
            "The `plan` review that session asked for has not run: ask for it again.\n",
            run.WriterCalls.Last().Prompt,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_an_edit_of_only_the_instructions_gets_no_review_from_the_runner()
    {
        using MockReviewedRun run = CreateHandoff(Handoff, [AskForCode, Ready], MockReviewedRun.FindsFault);
        run.Write = request => File.AppendAllText(Path.Combine(request.Folder, "AGENTS.md"), "An own rule.\n");

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["code"], result.ReviewKinds);
    }

    [Theory]
    [InlineData(MockReviewedRun.FindsNothing, Ready)]
    [InlineData(MockReviewedRun.FindsSomethingSmall, Ready)]
    [InlineData(MockReviewedRun.FindsFault, "BLOCKED which fee?")]
    public async Task Assert_a_clean_review_or_a_blocked_writer_gets_no_review_from_the_runner(
        string review,
        string reply)
    {
        using MockReviewedRun run = CreateFixingHandoff([AskForCode, reply], review);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["code"], result.ReviewKinds);
        Assert.Equal(ReplyLine.Read(reply), result.Reply);
    }

    [Fact]
    public async Task Assert_a_writer_that_changed_nothing_gets_no_review_from_the_runner()
    {
        using MockReviewedRun run = CreateHandoff(Handoff, [AskForCode, Ready], MockReviewedRun.FindsFault);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["code"], result.ReviewKinds);
    }

    [Fact]
    public async Task Assert_a_fix_review_the_writer_asks_for_keeps_its_range_and_is_not_doubled()
    {
        using MockReviewedRun run = CreateFixingHandoff(
            [AskForCode, AskForFix, Ready],
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsNothing);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["code", "fix"], result.ReviewKinds);
        Assert.Contains("Range: HEAD~2..HEAD.", run.ReviewerCalls.Last().Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_runner_asks_for_no_sixth_pass()
    {
        using MockReviewedRun run = CreateFixingHandoff(
            [AskForCode, Ready, Ready, Ready, Ready, Ready],
            [.. Enumerable.Repeat(MockReviewedRun.FindsFault, count: 5)]);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["code", "fix", "fix", "fix", "fix"], result.ReviewKinds);
        Assert.Equal(new Ready(), result.Reply);
    }

    [Fact]
    public async Task Assert_the_stored_reply_stays_the_writers_when_the_runners_review_says_nothing()
    {
        using MockReviewedRun run =
            CreateFixingHandoff([AskForCode, Ready], MockReviewedRun.FindsFault, "");

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(new Ready(), result.Reply);
        Assert.Equal(nameof(ReviewVerdict.Unreadable), result.ReviewVerdict);
    }

    [Theory]
    [InlineData($"{MockReviewedRun.FindsFault}\nThat is all.")]
    [InlineData("I could not finish the review.")]
    public async Task Assert_the_runner_goes_by_the_verdict_recorded_for_the_pass(string review)
    {
        using MockReviewedRun run =
            CreateFixingHandoff([AskForCode, Ready, Ready], review, MockReviewedRun.FindsNothing);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["code", "fix"], result.ReviewKinds);
    }

    [Fact]
    public async Task Assert_the_runners_review_shows_a_fix_that_the_writers_own_index_hides()
    {
        List<string> reviewed = [];
        using MockReviewedRun run = CreateFixingHandoff(
            [AskForCode, Ready, Ready],
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsNothing);
        Action<SessionRequest> write = run.Write;
        run.Write = request =>
        {
            RunGit(request, "update-index", "--skip-worktree", MockRepository.CodeFile);
            write(request);
        };
        run.Review = request => reviewed.Add(RunGit(request, "show", "HEAD"));

        await run.RunToResultAsync();

        Assert.Contains($"+{FixLine}", reviewed[^1], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AskForCode, "code", MockReviewedRun.FindsNothing, MockReviewedRun.FindsFault)]
    [InlineData(AskForFinal, "final", MockReviewedRun.FindsNothing, MockReviewedRun.FindsFault)]
    [InlineData(
        AskForCode,
        "code",
        "Verdict: Not clean, a secret is logged.",
        $"{MockReviewedRun.FindsFault}\n\nVerdict: Not clean, a secret is logged.")]
    public async Task Assert_findings_stay_open_over_a_security_review_until_a_fix_review_covers_them(
        string asked,
        string kind,
        string security,
        string covered)
    {
        using MockReviewedRun run = CreateHandoff(
            Handoff,
            [asked, AskForSecurity, Ready, Ready],
            MockReviewedRun.FindsFault,
            security,
            MockReviewedRun.FindsNothing);
        int writerSessions = 0;
        run.Write = request =>
        {
            writerSessions++;
            string fix = writerSessions == 3 ? $"{FixLine}\n" : "";
            File.AppendAllText(Path.Combine(request.Folder, MockRepository.CodeFile), fix);
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal([kind, "security", "fix"], result.ReviewKinds);
        string prompt = run.ReviewerCalls.Last().Prompt;
        Assert.Contains($"Findings: {covered}", prompt, StringComparison.Ordinal);
        Assert.Contains("Push output: ../tmp/check.txt.", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_passes_of_an_earlier_review_do_not_count_against_a_later_one()
    {
        using MockReviewedRun run = CreateHandoff(
            Handoff,
            [AskForSpec, AskForPlan, AskForCode, AskForSecurity, AskForFinal, Ready, Ready],
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsNothing,
            MockReviewedRun.FindsNothing,
            MockReviewedRun.FindsNothing,
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsNothing);
        int writerSessions = 0;
        run.Write = request =>
        {
            writerSessions++;
            string fix = writerSessions == 6 ? $"{FixLine}\n" : "";
            File.AppendAllText(Path.Combine(request.Folder, MockRepository.CodeFile), fix);
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["spec", "plan", "code", "security", "final", "fix"], result.ReviewKinds);
    }

    private static string RunGit(SessionRequest request, params string[] arguments) =>
        Git.Run(request.Folder, request.ExtraEnvironment, arguments);

    private static MockReviewedRun CreateFixingHandoff(string[] replies, params string[] reviews)
    {
        MockReviewedRun run = CreateHandoff(Handoff, replies, reviews);
        int writerSessions = 0;
        run.Write = request =>
        {
            writerSessions++;
            string fix = string.Concat(Enumerable.Repeat($"{FixLine}\n", writerSessions - 1));
            File.AppendAllText(Path.Combine(request.Folder, MockRepository.CodeFile), fix);
        };
        return run;
    }

    private static string ReadCode(SessionRequest request) =>
        File.ReadAllText(Path.Combine(request.Folder, MockRepository.CodeFile));
}
