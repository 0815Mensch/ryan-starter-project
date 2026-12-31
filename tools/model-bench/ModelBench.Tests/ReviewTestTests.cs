using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ReviewTestTests : IDisposable
{
    private const string Haiku = "haiku";

    private const string LocalModel = "gpt-oss:20b";

    private const string Planted = "planted-1";
    private const int Models = 2;
    private const int Cases = 3;
    private const int RepeatsOfAReview = 3;
    private const int ReviewsOfAModel = Cases * RepeatsOfAReview;
    private const int SetsOfCheckedFiles = Cases;

    private static readonly Limits Limits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly MockTime _time =
        new MockTime(DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds).AddMinutes(-10));

    private readonly Ticket _ticket;

    public ReviewTestTests()
    {
        _ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        MockReviewPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
    }

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_each_model_reviews_each_case_3_times_with_skills_only()
    {
        AddThreeMoreTickets();
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);

        ReviewTestResult result = await RunAsync(sessions, Haiku, "sonnet");

        Assert.Equal(2 * ReviewsOverFourTickets, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
        Assert.Equal(2 * ReviewsOverFourTickets, sessions.Requests.Count);
        Assert.All(sessions.Requests, call => Assert.Equal(SkillSet.Full, call.Skills));
        Assert.All(sessions.Requests, call => Assert.Equal(Role.Reviewer, call.Role));
        Assert.Equal(2 * ReviewsOverFourTickets, Store.ReadAll().Count);
    }

    [Fact]
    public async Task Assert_reviews_of_the_two_build_places_lie_in_two_folders()
    {
        string[] call = ["--review-test", Haiku, "--builds", "local"];
        ExitCode exit = await Command(Reviewing(MockReviewedRun.FindsNothing)).RunAsync(call, _repository.Files.Root);
        await RunAsync(Reviewing(MockReviewedRun.FindsNothing), MockBuildHost.PassingAs(BuildPlace.Sandbox), Haiku);

        Assert.Equal(ExitCode.Done, exit);

        Assert.True(File.Exists(Locate(place: "reviews-local", setup: "haiku@low+skills", file: "result.json")));
        Assert.True(File.Exists(Locate(place: "reviews", setup: "haiku@low+skills", file: "result.json")));
        Assert.True(File.Exists(Locate(place: "reviews", setup: "haiku@low+skills", file: "transcript-1.jsonl")));
        Assert.Equal(2 * ReviewsOfAModel, Store.ReadAll().Count);
    }

    [Fact]
    public async Task Assert_the_reviewer_sees_neither_hidden_tests_nor_the_defect_line()
    {
        List<string> seen = [];
        MockSessions sessions = Watching(request =>
        {
            string[] files = Directory.GetFiles(request.WorkFolder, "*", SearchOption.AllDirectories);
            seen.AddRange([request.Prompt, .. files.Select(file => file + "\n" + File.ReadAllText(file))]);
        });

        await RunAsync(sessions, Haiku);

        Assert.NotEmpty(seen);
        Assert.DoesNotContain(seen, text => text.Contains(MockRepository.HiddenFile, StringComparison.Ordinal));
        Assert.DoesNotContain(seen, text => text.Contains(MockRepository.PlantedLine, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_claude_reviewer_may_build_and_test()
    {
        List<bool> canBuild = [];
        MockSessions sessions = Watching(request => canBuild.Add(GuardScope.Read(request).CanBuild));

        await RunAsync(sessions, Haiku);

        Assert.Equal(Enumerable.Repeat(element: true, ReviewsOfAModel), canBuild);
    }

    [Fact]
    public async Task Assert_a_local_model_reviews_in_the_winners_wrapper_else_claude_code()
    {
        MockSessions unrecorded = Reviewing(MockReviewedRun.FindsNothing);
        await RunAsync(unrecorded, LocalModel);
        RecordWinner(Wrapper.Pi);
        MockSessions recorded = Reviewing(MockReviewedRun.FindsNothing);

        await RunAsync(recorded, LocalModel);

        Assert.All(unrecorded.Requests, call => Assert.Equal(Wrapper.ClaudeCode, call.Wrapper));
        Assert.Equal(ReviewsOfAModel, recorded.Requests.Count);
        Assert.All(recorded.Requests, call => Assert.Equal(Wrapper.Pi, call.Wrapper));
    }

    [Fact]
    public async Task Assert_committing_a_case_pushes_nothing_and_starts_no_build()
    {
        using TemporaryFolder folder = TemporaryFolder.Create("test-push");
        string marker = Path.Combine(folder.Path, "pushed").Replace('\\', '/');
        string hook = Path.Combine(_repository.Files.Root, ".githooks/pre-push");
        TestFile.Write(path: hook, text: $"#!/bin/sh\necho 'pre-push: refused, $*' >&2\necho ran > '{marker}'\n");
        int builds = 0;
        MockBuildHost host = new MockBuildHost(command =>
        {
            builds++;
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        await RunAsync(Reviewing(MockReviewedRun.FindsNothing), host, Haiku);

        Assert.False(File.Exists(marker));
        Assert.Equal(SetsOfCheckedFiles, builds);
    }

    [Fact]
    public async Task Assert_a_failed_or_unreadable_review_is_stored_and_not_repeated()
    {
        const int failures = 4;
        int calls = 0;
        MockSessions sessions = new MockSessions(_ => ++calls <= failures
            ? MockSessions.ReadFixture("turn-cap.jsonl")
            : Reply("I could not tell."));
        await RunAsync(sessions, Haiku);
        MockSessions second = Reviewing(MockReviewedRun.FindsNothing);

        ReviewTestResult again = await RunAsync(second, Haiku);

        Assert.DoesNotContain(second.Requests, call => call.Skills == SkillSet.Full);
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

        await RunAsync(Reviewing(review), Haiku);

        Assert.All(Store.ReadAll(), stored => Assert.Equal(ReviewVerdict.NotClean, stored.Verdict));
        Assert.All(Store.ReadAll(), stored => Assert.Empty(ReviewFindings.Read(stored.Findings)));
    }

    [Fact]
    public async Task Assert_a_usage_limit_waits_and_repeats()
    {
        List<DateTimeOffset> calls = [];
        MockSessions sessions = new MockSessions(_ =>
        {
            calls.Add(_time.GetUtcNow());
            return calls.Count == 1
                ? MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp)
                : Reply(MockReviewedRun.FindsNothing);
        });

        ReviewTestResult result = await RunAsync(sessions, Haiku);

        Assert.Equal(ReviewsOfAModel, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
        Assert.Equal(ReviewsOfAModel + 1, calls.Count);
        Assert.Equal(TimeSpan.FromMinutes(11), calls[1] - calls[0]);
        Assert.Contains("resumes at", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_failed_login_or_lost_sandbox_stops_and_stores_nothing()
    {
        MockSessions loggedOut = Failing(MockSessions.ReadFixture("not-logged-in.jsonl"));
        MockSessions lost = Failing(new NotStarted("The sandbox was lost."));

        ReviewTestResult afterLogin = await RunAsync(loggedOut, Haiku);
        ReviewTestResult afterSandbox = await RunAsync(lost, Haiku);

        Assert.Contains("Not logged in", ReasonOf(afterLogin), StringComparison.Ordinal);
        Assert.Contains("lost", ReasonOf(afterSandbox), StringComparison.Ordinal);
        Assert.Single(loggedOut.Requests);
        Assert.Single(lost.Requests);
        Assert.Empty(Store.ReadAll());
    }

    [Fact]
    public async Task Assert_a_changed_case_or_review_prompt_gives_a_new_key()
    {
        await RunAsync(Reviewing(MockReviewedRun.FindsNothing), Haiku);
        MockSessions newLine = Reviewing(MockReviewedRun.FindsNothing);
        TestFile.Write(path: Path.Combine(_ticket.Folder, Planted + ".md"), text: "Another line.");
        await RunAsync(newLine, Haiku);
        MockSessions newCase = Reviewing(MockReviewedRun.FindsNothing);
        string diff = Path.Combine(_ticket.Folder, Planted + ".diff");
        string changes = await File.ReadAllTextAsync(diff, TestContext.Current.CancellationToken);
        TestFile.Write(path: diff, text: changes.Replace("= 51;", "= 53;", StringComparison.Ordinal));
        await RunAsync(newCase, Haiku);
        MockSessions newPrompt = Reviewing(MockReviewedRun.FindsNothing);
        TestFile.Write(path: Path.Combine(_repository.Files.BenchFolder, "review.md"), text: "Review it again.");

        await RunAsync(newPrompt, Haiku);

        Assert.DoesNotContain(newLine.Requests, call => call.Skills == SkillSet.Full);
        Assert.Equal(RepeatsOfAReview, newCase.Requests.Count);
        Assert.Equal(ReviewsOfAModel, newPrompt.Requests.Count);
    }

    [Fact]
    public async Task Assert_an_unfinished_review_folder_is_emptied_first()
    {
        string stray = Locate(place: "reviews-local", setup: "haiku@low+skills", file: "stray.txt");
        TestFile.Write(path: stray, text: "left over");

        await RunAsync(Reviewing(MockReviewedRun.FindsNothing), Haiku);

        Assert.False(File.Exists(stray));
    }

    [Fact]
    public async Task Assert_reviews_in_bubblewrap_are_kept_apart()
    {
        await RunAsync(Reviewing(MockReviewedRun.FindsNothing), Bubblewrap(), Haiku);

        Assert.True(File.Exists(Locate(place: "reviews-bwrap", setup: "haiku@low+skills", file: "result.json")));
        Assert.False(Directory.Exists(Path.Combine(ResultsFolder, "reviews")));
        Assert.All(Store.ReadAll(), stored => Assert.Equal(BuildPlace.Bubblewrap, stored.Place));
    }

    [Fact]
    public async Task Assert_a_review_test_with_bwrap_makes_all_72_reviews_over_two_calls()
    {
        AddThreeMoreTickets();
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);
        await RunAsync(sessions, Bubblewrap(), Haiku);

        ReviewTestResult result = await RunAsync(sessions, Bubblewrap(), Haiku);

        Assert.Equal(72, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
        Assert.Equal(36, PromptsOf(sessions, SkillSet.None).Count());
        Assert.Equal(36, PromptsOf(sessions, SkillSet.Full).Count());
        Assert.StartsWith(
            new ShellWrapper(["sandbox"]).PromptNote,
            PromptsOf(sessions, SkillSet.None).First(),
            StringComparison.Ordinal);
    }

    [Fact]
    public Task Assert_a_local_reviewer_is_refused_with_bubblewrap() => AssertRefusedAsync("bwrap");

    [Fact]
    public Task Assert_builds_on_the_computer_are_refused_with_a_local_reviewer() => AssertRefusedAsync("local");

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    private ReviewStore Store => new ReviewStore(ResultsFolder);

    private void RecordWinner(Wrapper wrapper) => TestFile.Write(
        path: Path.Combine(ResultsFolder, StageRecords.WinnerFile),
        text: WrapperNames.NameOf(wrapper) + "\n");

    private CommandLine Command(ISessionRunner sessions) =>
        MockCommandLine.Create(sessions, _output);

    private static Finished Reply(string review) =>
        MockReviewedRun.Finish(session: "review", model: MockSessions.ExactModel, reply: review);

    private static MockSessions Reviewing(string review) => new MockSessions(_ => Reply(review));

    private static MockSessions Watching(Action<SessionRequest> watch) => new MockSessions(request =>
    {
        watch(request);
        return Reply(MockReviewedRun.FindsNothing);
    });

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
        ExitCode exit = await Command(sessions).RunAsync(call, _repository.Files.Root);

        Assert.Equal(ExitCode.WrongCall, exit);
        Assert.Contains($"Not possible with --builds {builds}", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    private string Locate(string place, string setup, string file) =>
        Path.Combine(ResultsFolder, place, _ticket.Name, Planted, setup, "1", file);

    private Task<ReviewTestResult> RunAsync(ISessionRunner sessions, params string[] reviewers) =>
        RunAsync(sessions, MockBuildHost.Passing, reviewers);

    private Task<ReviewTestResult> RunAsync(ISessionRunner sessions, IBuildHost host, params string[] reviewers) =>
        new ReviewTest(new ReviewBench(
                _repository.Files,
                sessions,
                MockSessions.LoadModelAsync,
                new RunOptions(new ResultStore(ResultsFolder), Limits, host),
                ResultsFolder,
                _time,
                _output))
            .RunAsync([.. reviewers.Select(ModelChoice.Parse)]);
}
