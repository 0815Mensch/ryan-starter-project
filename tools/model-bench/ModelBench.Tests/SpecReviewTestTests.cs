using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockReviewTest;

namespace ModelBench.Tests;

public sealed class SpecReviewTestTests : IDisposable
{
    private const string LocalModel = "gpt-oss:20b";

    private static readonly string[] CaseNames = ["clean", "planted-1", "planted-2"];

    private readonly MockReviewTest _reviews = new MockReviewTest();

    public SpecReviewTestTests() => MockPlantedSpecs.Write(_reviews.Ticket);

    private ReviewStore Store => ReviewStore.OfSpecReviews(_reviews.ResultsFolder);

    public void Dispose() => _reviews.Dispose();

    [Fact]
    public async Task Assert_each_model_reviews_each_spec_case_3_times_with_skills()
    {
        MockSessions sessions = Reviewing();

        ExitCode exit = await _reviews.CallAsync(
            sessions, "--spec-review-test", "haiku,sonnet", "--builds", "local");

        Assert.Equal(ExitCode.Done, exit);
        Assert.Equal(2 * ReviewsOfAModel, sessions.Requests.Count);
        Assert.All(sessions.Requests, call => Assert.Equal(SkillSet.Full, call.Skills));
        Assert.All(sessions.Requests, call => Assert.Contains("Kind: spec.", call.Prompt, StringComparison.Ordinal));
        IEnumerable<string> expected =
            from setup in new[] { "haiku@low+skills", "sonnet@low+skills" }
            from name in CaseNames
            from repeat in Enumerable.Range(1, RepeatsOfAReview)
            select $"{setup} {name} {repeat.ToString(CultureInfo.InvariantCulture)}";
        IEnumerable<string> stored = Store.ReadAll().Select(review =>
            $"{review.Setup} {review.Case} {review.Repeat.ToString(CultureInfo.InvariantCulture)}");
        Assert.Equal(expected.Order(StringComparer.Ordinal), stored.Order(StringComparer.Ordinal));
        Assert.All(Store.ReadAll(), review => Assert.Equal(MockReviewedRun.FindsNothing, review.Findings));
    }

    [Fact]
    public async Task Assert_a_local_model_reviews_in_the_winner_with_skills_else_claude_code()
    {
        MockSessions unrecorded = Reviewing();
        await RunAsync(unrecorded, LocalModel);
        TestFile.Write(
            path: Path.Combine(_reviews.ResultsFolder, StageRecords.WinnerFile),
            text: WrapperNames.NameOf(Wrapper.Pi) + "\n");
        MockSessions recorded = Reviewing();

        await RunAsync(recorded, LocalModel);

        Assert.All(unrecorded.Requests, call => Assert.Equal(Wrapper.ClaudeCode, call.Wrapper));
        Assert.Equal(ReviewsOfAModel, recorded.Requests.Count);
        Assert.All(recorded.Requests, call => Assert.Equal(Wrapper.Pi, call.Wrapper));
    }

    [Fact]
    public async Task Assert_a_usage_limit_waits_and_a_current_review_is_not_made_again()
    {
        List<DateTimeOffset> calls = [];
        MockSessions limited = new MockSessions(_ =>
        {
            calls.Add(_reviews.Time.GetUtcNow());
            return calls.Count == 1
                ? MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp)
                : Reply(MockReviewedRun.FindsNothing);
        });
        await RunAsync(limited, Haiku);
        MockSessions again = Reviewing();

        ReviewTestResult result = await RunAsync(again, Haiku);

        Assert.Equal(ReviewsOfAModel + 1, calls.Count);
        Assert.Equal(TimeSpan.FromMinutes(11), calls[1] - calls[0]);
        Assert.Empty(again.Requests);
        Assert.Equal(ReviewsOfAModel, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
    }

    [Fact]
    public async Task Assert_the_start_check_comes_before_the_first_spec_review()
    {
        MockStartCheck check = new MockStartCheck { Failure = "The start check failed." };
        MockSessions sessions = Reviewing();
        using StringWriter output = new StringWriter();
        CommandLine commandLine =
            new CommandLine(sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), output)
            {
                StartCheck = check,
            };

        ExitCode exit = await commandLine.RunAsync(
            ["--spec-review-test", Haiku, "--builds", "local"], _reviews.Files.Root);

        Assert.Equal(ExitCode.Stopped, exit);
        Assert.Equal([SkillSet.Full], Assert.Single(check.Requests).TrialSkills);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public void Assert_local_spec_reviewers_get_no_trial_session() =>
        Assert.Empty(StartCheckRequest.ListSpecReviewTrialSkills([ModelChoice.Parse(LocalModel)]));

    [Fact]
    public async Task Assert_a_failed_login_stores_no_spec_review_and_ends_the_test()
    {
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("not-logged-in.jsonl"));

        ReviewTestResult result = await RunAsync(sessions, Haiku);

        string reason = Assert.IsType<ReviewTestResult.Stopped>(result).Reason;
        Assert.Contains("Not logged in", reason, StringComparison.Ordinal);
        Assert.Single(sessions.Requests);
        Assert.Empty(Store.ReadAll());
    }

    [Fact]
    public async Task Assert_a_hole_in_the_guard_stores_no_spec_review_and_is_kept()
    {
        MockSessions sessions = new MockSessions(
            request => MockOutsideRead.GotThrough(request, Reply(MockReviewedRun.FindsNothing)));

        ReviewTestResult result = await RunAsync(sessions, Haiku);

        Assert.IsType<ReviewTestResult.Stopped>(result);
        Assert.Single(sessions.Requests);
        Assert.Empty(Store.ReadAll());
        RunCalls hole = Assert.Single(new HoleStore(_reviews.ResultsFolder).ReadAll());
        Assert.Equal($"spec-reviews-local/{_reviews.Ticket.Name}/clean/haiku@low+skills/1", hole.Run);
    }

    [Theory]
    [InlineData("--ticket", "1-1-due-day-fee")]
    [InlineData("haiku+skills", "sonnet")]
    public async Task Assert_a_spec_review_test_takes_no_ticket_and_no_setup(string name, string value)
    {
        MockSessions sessions = Reviewing();

        ExitCode exit = await _reviews.CallAsync(sessions, "--spec-review-test", Haiku, name, value);

        Assert.Equal(ExitCode.WrongCall, exit);
        Assert.Contains($"--spec-review-test takes no {name}", _reviews.Output, StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    private static MockSessions Reviewing() => new MockSessions(_ => Reply(MockReviewedRun.FindsNothing));

    private Task<ReviewTestResult> RunAsync(MockSessions sessions, string model)
    {
        RunOptions options = new RunOptions(
            new ResultStore(_reviews.ResultsFolder),
            ReviewLimits,
            MockBuildHost.Passing);
        ReviewBench bench = new ReviewBench(
            _reviews.Files,
            sessions,
            MockSessions.LoadModelAsync,
            options,
            _reviews.ResultsFolder,
            _reviews.Time,
            TextWriter.Null);
        return new SpecReviewTest(bench).RunAsync([ModelChoice.Parse(model)]);
    }
}
