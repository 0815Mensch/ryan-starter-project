using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ReviewLoopTests
{
    private const string MendedLine = "    public const int Cents = 7;";

    [Fact]
    public async Task Assert_a_clean_first_review_ends_the_loop()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal([Role.Writer, Role.Reviewer], run.Sessions.Requests.Select(call => call.Role));
        Assert.Equal(1, result.ReviewRounds);
        Assert.Equal(nameof(ReviewVerdict.Clean), result.ReviewVerdict);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public async Task Assert_a_not_clean_verdict_with_text_after_it_goes_on_to_the_fix()
    {
        using MockReviewedRun run = new MockReviewedRun(
            $"{MockReviewedRun.FindsFault}\n\nI hope this helps.",
            MockReviewedRun.FindsNothing);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(2, run.WriterCalls.Count());
        Assert.Equal(2, result.ReviewRounds);
        Assert.Equal(nameof(ReviewVerdict.Clean), result.ReviewVerdict);
    }

    [Fact]
    public async Task Assert_each_review_is_a_new_session_and_each_fix_resumes_the_writer()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        Assert.Equal(["", MockReviewedRun.WriterSession], run.WriterCalls.Select(call => call.ResumeId));
        Assert.Equal(["", ""], run.ReviewerCalls.Select(call => call.ResumeId));
        Assert.Equal(2, run.ReviewerCalls.Select(call => call.Folder).Distinct().Count());
        SessionRequest fix = run.WriterCalls.Last();
        Assert.Contains(MockReviewedRun.FindsFault, fix.Prompt, StringComparison.Ordinal);
        Assert.Contains("Fix the Critical and Important findings", fix.Prompt, StringComparison.Ordinal);
        Assert.Equal(run.WriterCalls.First().Folder, fix.Folder);
    }

    [Fact]
    public async Task Assert_the_writer_fixes_at_most_4_times()
    {
        using MockReviewedRun run =
            new MockReviewedRun([.. Enumerable.Repeat(MockReviewedRun.FindsFault, count: 6)]);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(5, run.ReviewerCalls.Count());
        Assert.Equal(5, run.WriterCalls.Count());
        Assert.Equal(5, result.ReviewRounds);
        Assert.Equal(nameof(ReviewVerdict.NotClean), result.ReviewVerdict);
        Assert.True(result.IsPassed, "The grade decides, not the reviewer.");
    }

    [Fact]
    public async Task Assert_a_fix_gets_only_what_is_left_of_the_writers_limits()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        int whole = MockReviewedRun.UsualLimits.Turns;
        Assert.Equal([whole, whole - MockReviewedRun.TurnsOfACall], run.WriterCalls.Select(call => call.TurnsLeft));
        Assert.Equal([whole, whole], run.ReviewerCalls.Select(call => call.TurnsLeft));
        Assert.True(run.WriterCalls.Last().TimeLeft < run.WriterCalls.First().TimeLeft);
    }

    [Fact]
    public async Task Assert_a_writer_without_turns_left_is_not_asked_to_fix()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault)
        {
            Limits = MockReviewedRun.UsualLimits with { Turns = MockReviewedRun.TurnsOfACall },
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Single(run.WriterCalls);
        Assert.Equal(FailReason.TurnCap, result.Reason);
    }

    [Fact]
    public async Task Assert_the_reviewer_gets_prompt_ticket_diff_and_measured_check_result()
    {
        BuildRun failing = new Ran(new Finished(ExitCode: 1, Output: "a red test", Errors: ""));
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing)
        {
            Host = MockBuildHost.Answering(failing),
            Write = MendFee,
        };

        await run.RunToResultAsync();

        SessionRequest review = Assert.Single(run.ReviewerCalls);
        Assert.StartsWith(MockReviewPrompt.Text, review.Prompt, StringComparison.Ordinal);
        Assert.Contains(MockRepository.TicketTitle, review.Prompt, StringComparison.Ordinal);
        Assert.Contains("+" + MendedLine, review.Prompt, StringComparison.Ordinal);
        Assert.Contains("<check result=\"failed\">", review.Prompt, StringComparison.Ordinal);
        Assert.Contains("a red test", review.Prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden tests", review.Prompt, StringComparison.Ordinal);
        Assert.Equal(MockReviewedRun.CreateModelId("sonnet"), review.ExactModel);
        Assert.Equal("high", review.Model.Level);
    }

    [Fact]
    public async Task Assert_the_bench_review_prompt_holds_the_spec()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        Assert.Contains(
            $"</ticket>\n\n<spec>\n{MockRepository.SpecText}\n</spec>\n\n<check",
            Assert.Single(run.ReviewerCalls).Prompt,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_reviewer_works_in_its_own_work_folder()
    {
        string found = "";
        ShellScope? scope = null;
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing) { Write = MendFee };
        run.Review = request =>
        {
            found = File.ReadAllText(Path.Combine(request.Folder, MockRepository.CodeFile));
            scope = GuardScope.Read(request);
            File.WriteAllText(Path.Combine(request.Folder, MockRepository.CodeFile), "// tried out");
        };

        await run.RunToResultAsync();

        string writerFolder = Assert.Single(run.WriterCalls).Folder;
        SessionRequest review = Assert.Single(run.ReviewerCalls);
        Assert.Contains(MendedLine, found, StringComparison.Ordinal);
        Assert.NotNull(scope);
        Assert.Equal(review.Folder, scope.Copy);
        Assert.True(scope.CanBuild);
        Assert.False(writerFolder.StartsWith(scope.WorkFolder, StringComparison.Ordinal));
        Assert.DoesNotContain("tried out", run.ReadRunFile("change.diff"), StringComparison.Ordinal);
        Assert.False(Directory.Exists(review.Folder), "Its work folder is removed after the run.");
    }

    [Fact]
    public async Task Assert_the_reviewers_folders_are_on_record_while_it_works()
    {
        string[] recorded = [];
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing);
        run.Review = _ => recorded = File.ReadAllLines(run.RunFolder + ".work-folders");

        await run.RunToResultAsync();

        SessionRequest review = Assert.Single(run.ReviewerCalls);
        string[] used = [review.Folder, review.SettingsFile];
        Assert.Equal(used.Select(path => Path.GetFullPath(Path.Combine(path, ".."))), recorded[^2..]);
    }

    [Fact]
    public async Task Assert_an_unreadable_verdict_ends_the_loop_and_is_recorded()
    {
        using MockReviewedRun run = new MockReviewedRun("- Critical: src/Toolshed/Fee.cs:4: The fee is wrong.");

        RunResult result = await run.RunToResultAsync();

        Assert.Single(run.WriterCalls);
        Assert.Equal(1, result.ReviewRounds);
        Assert.Equal(nameof(ReviewVerdict.Unreadable), result.ReviewVerdict);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public async Task Assert_a_reviewer_at_its_cap_ends_the_run_as_failed()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault) { Write = MendFee };
        run.AddReview(MockSessions.ReadFixture("turn-cap.jsonl"));

        RunResult result = await run.RunToResultAsync();

        Assert.False(result.IsPassed);
        Assert.Equal(FailReason.TurnCap, result.Reason);
        Assert.Equal(1, result.ReviewRounds);
        Assert.Equal(nameof(ReviewVerdict.NotClean), result.ReviewVerdict);
        Assert.Contains("+" + MendedLine, run.ReadRunFile("change.diff"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_usage_limit_of_the_reviewer_stores_no_result()
    {
        using MockReviewedRun run = new MockReviewedRun();
        Finished limited = MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp);
        run.AddReview(limited);

        Assert.IsType<Waiting>(await run.RunAsync());

        Assert.Equal(
            MockLaunch.NameMissingLists(limited.Output, MockLaunch.Expect(LaunchMode.WithoutSkills)),
            run.ReadRunFile("unfinished/stopped.jsonl"));
        Assert.False(ResultStore.TryRead(run.RunFolder, out _));
    }

    [Fact]
    public async Task Assert_a_check_that_throws_in_the_review_loop_keeps_the_change_and_transcripts()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing)
        {
            Host = MockBuildHost.Answering(new Lost("the sandbox is gone")),
            Write = MendFee,
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => run.RunAsync());

        Assert.Contains("+" + MendedLine, run.ReadRunFile("unfinished/change.diff"), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(run.RunFolder, "unfinished", "transcript-1.jsonl")));
        Assert.False(ResultStore.TryRead(run.RunFolder, out _));
    }

    [Fact]
    public async Task Assert_a_stop_after_a_review_keep_keeps_the_earlier_change_diff()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no mkfifo.");
        string? writerFolder = null;
        using MockReviewedRun run = new MockReviewedRun
        {
            Write = request =>
            {
                writerFolder ??= request.Folder;
                MendFee(request);
            },
            Review = _ => MockPipe.AddPipeThatGitRefuses(writerFolder!),
        };
        run.AddReview(MockSessions.ReadFixture("not-logged-in.jsonl"));

        Assert.IsType<Stopped>(await run.RunAsync());

        Assert.Contains("+" + MendedLine, run.ReadRunFile("unfinished/change.diff"), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(run.RunFolder, "unfinished", "keep-error.txt")));
    }

    [Fact]
    public async Task Assert_reviewer_tokens_are_kept_apart_by_role_and_model()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(
            [
                (Role.Writer, MockReviewedRun.CreateModelId("haiku"), MockReviewedRun.TokensOfACall),
                (Role.Reviewer, MockReviewedRun.CreateModelId("sonnet"), 2L * MockReviewedRun.TokensOfACall),
            ],
            result.Usage.Select(usage => (usage.Role, usage.Model, usage.Tokens.Output)));
        Assert.Equal(4 * MockReviewedRun.TurnsOfACall, result.Turns);
    }

    [Fact]
    public async Task Assert_the_transcript_of_each_session_is_stored_in_order()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        Assert.Equal(
            [MockReviewedRun.WriterSession, "review-1", MockReviewedRun.WriterSession, "review-2"],
            Enumerable.Range(1, 4).Select(number =>
                Transcript.Read(run.ReadRunFile($"transcript-{number}.jsonl")).SessionId));
    }

    [Fact]
    public async Task Assert_an_outside_path_of_the_reviewer_without_a_result_is_named()
    {
        using MockReviewedRun run = new MockReviewedRun();
        run.AddReview(MockSessions.Finish(string.Join(
            '\n',
            GuardedCalls.FormatFileCall("toolu_killed", "Read", "/etc/x"),
            Fixture.Read("session.jsonl"))));

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.None, result.Reason);
        Assert.Equal(["Read: /etc/x"], result.Flags);
    }

    [Fact]
    public async Task Assert_only_in_a_sandbox_the_reviewers_prompt_tells_how_the_shell_works()
    {
        using MockReviewedRun plain = new MockReviewedRun(MockReviewedRun.FindsNothing);
        using MockReviewedRun closedIn = new MockReviewedRun(MockReviewedRun.FindsNothing)
        {
            Host = MockBuildHost.PassingInSandbox,
        };

        await plain.RunToResultAsync();
        await closedIn.RunToResultAsync();

        string prompt = Assert.Single(plain.ReviewerCalls).Prompt;
        Assert.DoesNotContain("sandbox", prompt, StringComparison.Ordinal);
        Assert.Equal(
            new ShellWrapper(["sandbox"]).PromptNote + prompt,
            Assert.Single(closedIn.ReviewerCalls).Prompt);
    }

    [Fact]
    public async Task Assert_the_note_about_the_shell_is_not_repeated_in_a_fix()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing)
        {
            Host = MockBuildHost.PassingInSandbox,
        };

        await run.RunToResultAsync();

        Assert.DoesNotContain("sandbox", run.WriterCalls.Last().Prompt, StringComparison.Ordinal);
    }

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
