using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockReviewTest;

namespace ModelBench.Tests;

public sealed partial class ReviewTestTests : IDisposable
{
    private const string LocalModel = "gpt-oss:20b";

    private const string Planted = "planted-1";

    private readonly MockReviewTest _reviews = new MockReviewTest();

    public void Dispose() => _reviews.Dispose();

    [Fact]
    public async Task Assert_each_model_reviews_each_case_3_times_with_skills_only()
    {
        AddThreeMoreTickets();
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);

        ReviewTestResult result = await _reviews.RunAsync(sessions, Haiku, "sonnet");

        Assert.Equal(2 * ReviewsOverFourTickets, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
        Assert.Equal(2 * ReviewsOverFourTickets, sessions.Requests.Count);
        Assert.All(sessions.Requests, call => Assert.Equal(SkillSet.WithoutSubagents, call.Skills));
        Assert.All(sessions.Requests, call => Assert.Equal(Role.Reviewer, call.Role));
        Assert.Equal(2 * ReviewsOverFourTickets, _reviews.Store.ReadAll().Count);
    }

    [Fact]
    public async Task Assert_a_review_with_skills_is_one_session_without_subagents()
    {
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);

        await _reviews.RunAsync(sessions, Haiku);

        Assert.All(sessions.Requests, call => Assert.Equal(SkillSet.WithoutSubagents, call.Skills));
        Assert.All(sessions.Requests, call => Assert.Equal(ReviewLimits.Turns, call.TurnsLeft));
        Assert.All(sessions.Requests, call => Assert.True(
            call.TimeLeft <= TimeSpan.FromMinutes(ReviewLimits.SessionMinutes)));
        ReviewResult stored = _reviews.Store.ReadAll()[0];
        ModelChoice model = ModelChoice.Parse(Haiku);
        Setup setup = new Setup(model, new WithReviewer(model), ReviewMethod.Handoff)
            .Resolve(new StageRecords(_reviews.ResultsFolder).ReadWinner());
        RunKeys keys = new RunKeys(_reviews.Files, MockSessions.LoadModelAsync, ReviewLimits)
        {
            IsOfOneSession = true,
        };
        RunKey ofTheCase = RunKey.ForCase(
            await keys.CreateAsync(_reviews.Ticket, setup, stored.Place, SandboxRules.NotUsed),
            ReviewCases.Of(_reviews.Ticket).Single(reviewCase => reviewCase.Name == stored.Case));
        Assert.Equal(RunKey.ForPrompt(ofTheCase, ChainReview.WritePrompt(ticketName: "<KEY>")), stored.Key);
    }

    [Fact]
    public async Task Assert_a_review_with_skills_stores_the_rule_texts_it_is_judged_by()
    {
        await _reviews.RunAsync(Reviewing(MockReviewedRun.FindsNothing), Haiku);

        Assert.All(
            _reviews.Store.ReadAll(),
            stored => Assert.All(
                MockSkills.ReviewRuleFiles,
                file => Assert.Contains($"Rules of {file}.", stored.JudgedBy, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Assert_a_review_stores_the_rule_texts_from_before_it_ran()
    {
        string file = MockSkills.ReviewRuleFiles[0];
        string path = Path.Combine(_reviews.Repository.Files.Root, file);

        await _reviews.RunAsync(Watching(_ => File.WriteAllText(path, "Changed during a review.")), Haiku);

        Assert.Single(
            _reviews.Store.ReadAll(),
            stored => stored.JudgedBy.Contains($"Rules of {file}.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_reviews_of_the_two_build_places_lie_in_two_folders()
    {
        string[] call = ["--review-test", Haiku, "--builds", "local"];
        ExitCode exit = await _reviews.CallAsync(Reviewing(MockReviewedRun.FindsNothing), call);
        await _reviews.RunAsync(
            Reviewing(MockReviewedRun.FindsNothing),
            MockBuildHost.PassingAs(BuildPlace.Sandbox),
            Haiku);

        Assert.Equal(ExitCode.Done, exit);

        Assert.True(File.Exists(Locate(place: "reviews-local", setup: "haiku@low+skills", file: "result.json")));
        Assert.True(File.Exists(Locate(place: "reviews", setup: "haiku@low+skills", file: "result.json")));
        Assert.True(File.Exists(Locate(place: "reviews", setup: "haiku@low+skills", file: "transcript-1.jsonl")));
        Assert.Equal(2 * ReviewsOfAModel, _reviews.Store.ReadAll().Count);
    }

    [Fact]
    public async Task Assert_a_local_model_reviews_in_the_winners_wrapper_else_claude_code()
    {
        MockSessions unrecorded = Reviewing(MockReviewedRun.FindsNothing);
        await _reviews.RunAsync(unrecorded, LocalModel);
        RecordWinner(Wrapper.Pi);
        MockSessions recorded = Reviewing(MockReviewedRun.FindsNothing);

        await _reviews.RunAsync(recorded, LocalModel);

        Assert.All(unrecorded.Requests, call => Assert.Equal(Wrapper.ClaudeCode, call.Wrapper));
        Assert.Equal(ReviewsOfAModel, recorded.Requests.Count);
        Assert.All(recorded.Requests, call => Assert.Equal(Wrapper.Pi, call.Wrapper));
    }

    [Fact]
    public async Task Assert_a_failed_or_unreadable_review_is_stored_and_not_repeated()
    {
        const int failures = 4;
        int calls = 0;
        MockSessions sessions = new MockSessions(_ => ++calls <= failures
            ? MockSessions.ReadFixture("turn-cap.jsonl")
            : Reply("I could not tell."));
        await _reviews.RunAsync(sessions, Haiku);
        MockSessions second = Reviewing(MockReviewedRun.FindsNothing);

        ReviewTestResult again = await _reviews.RunAsync(second, Haiku);

        Assert.DoesNotContain(second.Requests, call => call.Skills == SkillSet.WithoutSubagents);
        ReviewResult[] stored =
            [.. Assert.IsType<ReviewTestResult.Done>(again).Results.Where(IsWithSkills)];
        Assert.Equal(failures, stored.Count(review => review.Reason == FailReason.TurnCap));
        Assert.Equal(
            ReviewsOfAModel - failures,
            stored.Count(review => review.Verdict == ReviewVerdict.Unreadable));
    }

    [Fact]
    public async Task Assert_not_clean_without_a_readable_finding_stays_not_clean()
    {
        const string review = "Findings:\nThe fee is wrong.\n\nVerdict: Not clean";

        await _reviews.RunAsync(Reviewing(review), Haiku);

        Assert.All(_reviews.Store.ReadAll(), stored => Assert.Equal(ReviewVerdict.NotClean, stored.Verdict));
        Assert.All(_reviews.Store.ReadAll(), stored => Assert.Empty(ReviewFindings.Read(stored.Findings)));
    }

    [Fact]
    public async Task Assert_a_usage_limit_waits_and_repeats()
    {
        List<DateTimeOffset> calls = [];
        MockSessions sessions = new MockSessions(_ =>
        {
            calls.Add(_reviews.Time.GetUtcNow());
            return calls.Count == 1
                ? MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp)
                : Reply(MockReviewedRun.FindsNothing);
        });

        ReviewTestResult result = await _reviews.RunAsync(sessions, Haiku);

        Assert.Equal(ReviewsOfAModel, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
        Assert.Equal(ReviewsOfAModel + 1, calls.Count);
        Assert.Equal(TimeSpan.FromMinutes(11), calls[1] - calls[0]);
        Assert.Contains("resumes at", _reviews.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_failed_login_or_lost_sandbox_stops_and_stores_nothing()
    {
        MockSessions loggedOut = Failing(MockSessions.ReadFixture("not-logged-in.jsonl"));
        MockSessions lost = Failing(new NotStarted("The sandbox was lost."));

        ReviewTestResult afterLogin = await _reviews.RunAsync(loggedOut, Haiku);
        ReviewTestResult afterSandbox = await _reviews.RunAsync(lost, Haiku);

        Assert.Contains("Not logged in", ReasonOf(afterLogin), StringComparison.Ordinal);
        Assert.Contains("lost", ReasonOf(afterSandbox), StringComparison.Ordinal);
        Assert.Single(loggedOut.Requests);
        Assert.Single(lost.Requests);
        Assert.Empty(_reviews.Store.ReadAll());
    }

    [Fact]
    public async Task Assert_a_changed_case_or_review_prompt_gives_a_new_key()
    {
        await _reviews.RunAsync(Reviewing(MockReviewedRun.FindsNothing), Haiku);
        MockSessions newLine = Reviewing(MockReviewedRun.FindsNothing);
        TestFile.Write(path: Path.Combine(_reviews.Ticket.Folder, Planted + ".md"), text: "Another line.");
        await _reviews.RunAsync(newLine, Haiku);
        MockSessions newCase = Reviewing(MockReviewedRun.FindsNothing);
        string diff = Path.Combine(_reviews.Ticket.Folder, Planted + ".diff");
        string changes = await File.ReadAllTextAsync(diff, TestContext.Current.CancellationToken);
        TestFile.Write(path: diff, text: changes.Replace("= 51;", "= 53;", StringComparison.Ordinal));
        await _reviews.RunAsync(newCase, Haiku);
        MockSessions newPrompt = Reviewing(MockReviewedRun.FindsNothing);
        TestFile.Write(path: Path.Combine(_reviews.Files.BenchFolder, "review.md"), text: "Review it again.");

        await _reviews.RunAsync(newPrompt, Haiku);

        Assert.DoesNotContain(newLine.Requests, call => call.Skills == SkillSet.WithoutSubagents);
        Assert.Equal(RepeatsOfAReview, newCase.Requests.Count);
        Assert.Equal(ReviewsOfAModel, newPrompt.Requests.Count);
    }

    [Fact]
    public async Task Assert_an_unfinished_review_folder_is_emptied_first()
    {
        string stray = Locate(place: "reviews-local", setup: "haiku@low+skills", file: "stray.txt");
        TestFile.Write(path: stray, text: "left over");

        await _reviews.RunAsync(Reviewing(MockReviewedRun.FindsNothing), Haiku);

        Assert.False(File.Exists(stray));
    }

    [Fact]
    public async Task Assert_two_calls_with_bwrap_review_every_ticket_and_are_kept_apart()
    {
        AddTicketWithPlantedChanges("1-2-second");
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);
        await _reviews.RunAsync(sessions, Bubblewrap(), Haiku);

        ReviewTestResult result = await _reviews.RunAsync(sessions, Bubblewrap(), Haiku);

        Assert.Equal(4 * ReviewsOfAModel, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
        Assert.Equal(2 * ReviewsOfAModel, PromptsOf(sessions, SkillSet.None).Count());
        Assert.Equal(2 * ReviewsOfAModel, PromptsOf(sessions, SkillSet.WithoutSubagents).Count());
        Assert.StartsWith(
            new ShellWrapper(["sandbox"]).PromptNote,
            PromptsOf(sessions, SkillSet.None).First(),
            StringComparison.Ordinal);
        Assert.True(File.Exists(Locate(place: "reviews-bwrap", setup: "haiku@low+skills", file: "result.json")));
        Assert.False(Directory.Exists(Path.Combine(_reviews.ResultsFolder, "reviews")));
        Assert.All(_reviews.Store.ReadAll(), stored => Assert.Equal(BuildPlace.Bubblewrap, stored.Place));
    }

    [Fact]
    public Task Assert_a_local_reviewer_is_refused_with_bubblewrap() => AssertRefusedAsync("bwrap");

    [Fact]
    public Task Assert_builds_on_the_computer_are_refused_with_a_local_reviewer() => AssertRefusedAsync("local");

    private void RecordWinner(Wrapper wrapper) => TestFile.Write(
        path: Path.Combine(_reviews.ResultsFolder, StageRecords.WinnerFile),
        text: WrapperNames.NameOf(wrapper) + "\n");

    private static MockSessions Reviewing(string review) => new MockSessions(_ => Reply(review));

    private static MockBuildHost Bubblewrap() => new MockBuildHost(MockBuildHost.Passing)
    {
        Place = BuildPlace.Bubblewrap,
        CreateWrapper = workspace => new ShellWrapper(["sandbox", workspace.Root]),
    };

    private static MockSessions Failing(ProcessOutcome outcome) => new MockSessions(_ => outcome);

    private static string ReasonOf(ReviewTestResult result) => Assert.IsType<ReviewTestResult.Stopped>(result).Reason;

    private static IEnumerable<string> PromptsOf(MockSessions sessions, SkillSet skills) =>
        sessions.Requests.Where(call => call.Skills == skills).Select(call => call.Prompt);

    private async Task AssertRefusedAsync(string builds)
    {
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);
        string[] call = ["--review-test", $"{Haiku},{LocalModel}", "--builds", builds];
        ExitCode exit = await _reviews.CallAsync(sessions, call);

        Assert.Equal(ExitCode.WrongCall, exit);
        Assert.Contains($"Not possible with --builds {builds}", _reviews.Output, StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    private string Locate(string place, string setup, string file) =>
        Path.Combine(_reviews.ResultsFolder, place, _reviews.Ticket.Name, Planted, setup, "1", file);
}
