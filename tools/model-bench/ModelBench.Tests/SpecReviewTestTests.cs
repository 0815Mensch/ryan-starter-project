using System.Globalization;
using ModelBench.Copies;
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

    private static readonly string[] SpecRuleFiles =
    [
        ".claude/skills/review-pass/SKILL.md",
        ".claude/skills/review-pass/kinds.md",
    ];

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
        Assert.All(sessions.Requests, call => Assert.Equal(SkillSet.WithoutSubagents, call.Skills));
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
    public async Task Assert_a_review_with_skills_is_one_session_without_subagents()
    {
        MockSessions sessions = Reviewing();

        await RunAsync(sessions, Haiku);

        Assert.All(sessions.Requests, call => Assert.Equal(SkillSet.WithoutSubagents, call.Skills));
        Assert.All(sessions.Requests, call => Assert.Equal(ReviewLimits.Turns, call.TurnsLeft));
        Assert.All(sessions.Requests, call => Assert.True(
            call.TimeLeft <= TimeSpan.FromMinutes(ReviewLimits.SessionMinutes)));
        ReviewResult stored = Store.ReadAll()[0];
        ModelChoice model = ModelChoice.Parse(Haiku);
        Setup setup = new Setup(model, new WithReviewer(model), ReviewMethod.Handoff)
            .Resolve(new StageRecords(_reviews.ResultsFolder).ReadWinner());
        RunKeys keys = new RunKeys(_reviews.Files, MockSessions.LoadModelAsync, ReviewLimits)
        {
            IsOfOneSession = true,
        };
        RunKey setupKey = await keys.CreateAsync(_reviews.Ticket, setup, stored.Place, SandboxRules.NotUsed);
        ReviewCase reviewCase = SpecReviewCases.Of(_reviews.Ticket).Single(found => found.Name == stored.Case);
        Assert.Equal(SpecReview.CreateKey(setupKey, reviewCase), stored.Key);
    }

    [Fact]
    public async Task Assert_a_stored_spec_review_holds_the_rule_texts_it_is_judged_by()
    {
        await RunAsync(Reviewing(), Haiku);

        Assert.NotEmpty(Store.ReadAll());
        Assert.All(
            Store.ReadAll(),
            stored => Assert.All(
                SpecRuleFiles,
                file => Assert.Contains($"Rules of {file}.", stored.JudgedBy, StringComparison.Ordinal)));
        Assert.All(
            Store.ReadAll(),
            stored => Assert.DoesNotContain("coding-guidelines", stored.JudgedBy, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_spec_review_stored_without_its_rule_texts_is_made_again()
    {
        await RunAsync(Reviewing(), Haiku);
        foreach (ReviewResult stored in Store.ReadAll())
        {
            Store.Save(stored with { JudgedBy = "" });
        }
        MockSessions again = Reviewing();

        await RunAsync(again, Haiku);

        Assert.Equal(ReviewsOfAModel, again.Requests.Count);
        Assert.All(Store.ReadAll(), stored => Assert.NotEqual("", stored.JudgedBy));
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

        ExitCode exit = await CreateCommandLine(sessions, check, TextWriter.Null).RunAsync(
            ["--spec-review-test", Haiku, "--builds", "local"], _reviews.Files.Root);

        Assert.Equal(ExitCode.Stopped, exit);
        Assert.Equal([SkillSet.WithoutSubagents], Assert.Single(check.Requests).TrialSkills);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_changed_spec_case_is_reviewed_again()
    {
        await RunAsync(Reviewing(), Haiku);
        string planted = Path.Combine(_reviews.Ticket.Folder, "spec-planted-1.diff");
        string diff = await File.ReadAllTextAsync(planted, TestContext.Current.CancellationToken);
        TestFile.Write(planted, diff.Replace("planted 1", "planted anew", StringComparison.Ordinal));
        MockSessions again = Reviewing();

        await RunAsync(again, Haiku);

        Assert.Equal(RepeatsOfAReview, again.Requests.Count);
    }

    [Fact]
    public async Task Assert_a_ticket_with_spec_cases_and_no_spec_stops_before_any_session()
    {
        File.Delete(Path.Combine(_reviews.Ticket.Folder, "spec.md"));
        MockStartCheck check = new MockStartCheck();
        MockSessions sessions = Reviewing();
        using StringWriter output = new StringWriter();

        ExitCode exit = await CreateCommandLine(sessions, check, output).RunAsync(
            ["--spec-review-test", Haiku, "--builds", "local"], _reviews.Files.Root);

        Assert.Equal(ExitCode.Stopped, exit);
        Assert.Contains(_reviews.Ticket.Name, output.ToString(), StringComparison.Ordinal);
        Assert.Empty(check.Requests);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public async Task Assert_no_ticket_with_spec_cases_is_said_before_the_start_check()
    {
        foreach (string planted in Directory.GetFiles(_reviews.Ticket.Folder, "spec-planted-*"))
        {
            File.Delete(planted);
        }

        MockStartCheck check = new MockStartCheck();
        using StringWriter output = new StringWriter();

        ExitCode exit = await CreateCommandLine(Reviewing(), check, output).RunAsync(
            ["--spec-review-test", Haiku, "--builds", "local"], _reviews.Files.Root);

        Assert.Equal(ExitCode.Done, exit);
        Assert.Contains("No ticket has spec cases", output.ToString(), StringComparison.Ordinal);
        Assert.Empty(check.Requests);
    }

    [Fact]
    public async Task Assert_a_local_model_with_a_small_context_stops_the_spec_review_test()
    {
        MockTemplate.Write(_reviews.Files);
        await using MockModelServer server = await MockModelServer.ListenAsync(
            new MockStart(Answers: [], Port: 0, Tell: _ => { }) { LoadedContextSize = 4096 });
        MockStartCheck check = new MockStartCheck();
        MockSessions sessions = Reviewing();
        using StringWriter output = new StringWriter();
        CommandLine commandLine =
            new CommandLine(sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), output)
            {
                ModelServer = server.Address,
                StartCheck = check,
            };

        ExitCode exit = await commandLine.RunAsync(["--spec-review-test", LocalModel], _reviews.Files.Root);

        Assert.Equal(ExitCode.Stopped, exit);
        Assert.Contains($"{LocalModel} (4096 tokens)", output.ToString(), StringComparison.Ordinal);
        Assert.Empty(check.Requests);
        Assert.Empty(sessions.Requests);
    }

    [Theory]
    [InlineData("local")]
    [InlineData("bwrap")]
    public async Task Assert_a_local_model_is_refused_in_a_spec_review_test_outside_the_sandbox(string builds)
    {
        MockSessions sessions = Reviewing();

        ExitCode exit = await _reviews.CallAsync(sessions, "--spec-review-test", LocalModel, "--builds", builds);

        Assert.Equal(ExitCode.WrongCall, exit);
        Assert.Contains($"Not possible with --builds {builds}", _reviews.Output, StringComparison.Ordinal);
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

    [Fact]
    public async Task Assert_only_the_named_tickets_have_their_specs_reviewed_as_often_as_repeats_says()
    {
        _reviews.Repository.AddTicket("1-2-second");
        MockPlantedSpecs.Write(
            Ticket.ReadAll(_reviews.Files.BenchFolder).Single(ticket => ticket.Name == "1-2-second"));
        MockSessions sessions = Reviewing();

        ExitCode exit = await _reviews.CallAsync(
            sessions,
            "--spec-review-test", Haiku, "--builds", "local", "--ticket", "1-2-second", "--repeats", "2");

        Assert.Equal(ExitCode.Done, exit);
        Assert.Equal(2 * CaseNames.Length, sessions.Requests.Count);
        Assert.All(Store.ReadAll(), review => Assert.Equal("1-2-second", review.Ticket));
    }

    [Fact]
    public async Task Assert_a_named_ticket_with_no_spec_case_is_refused()
    {
        _reviews.Repository.AddTicket("1-2-second");
        _reviews.Repository.AddPlantedChanges("1-2-second");
        MockSessions sessions = Reviewing();

        ExitCode exit = await _reviews.CallAsync(
            sessions, "--spec-review-test", Haiku, "--builds", "local", "--ticket", "1-2-second");

        Assert.Equal(ExitCode.WrongCall, exit);
        Assert.Contains("no case of this test: 1-2-second", _reviews.Output, StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    [Theory]
    [InlineData("--judge", "now")]
    [InlineData("haiku+skills", "sonnet")]
    public async Task Assert_a_spec_review_test_takes_no_other_option_and_no_setup(string name, string value)
    {
        MockSessions sessions = Reviewing();

        ExitCode exit = await _reviews.CallAsync(sessions, "--spec-review-test", Haiku, name, value);

        Assert.Equal(ExitCode.WrongCall, exit);
        Assert.Contains($"--spec-review-test takes no {name}", _reviews.Output, StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    private static MockSessions Reviewing() => new MockSessions(_ => Reply(MockReviewedRun.FindsNothing));

    private static CommandLine CreateCommandLine(MockSessions sessions, IStartCheck check, TextWriter output) =>
        new CommandLine(sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), output)
        {
            StartCheck = check,
        };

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
