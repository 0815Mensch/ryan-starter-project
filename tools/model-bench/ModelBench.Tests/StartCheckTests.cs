using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class StartCheckTests : IDisposable
{
    private const string BuildError = "error CS0246: The type or namespace name 'Shelf' could not be found";

    private const string Failure = "The start check";

    private const string LostSandbox = "The sandbox was removed.";

    private const int UsualTurns = 200;

    private const int TrialTurns = 5;

    private static readonly TimeSpan TrialTime = TimeSpan.FromMinutes(5);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    public StartCheckTests() => MockSkills.Write(_repository.Files);

    public void Dispose() => _repository.Dispose();

    [Fact]
    public async Task Assert_a_failed_build_stops_before_any_session()
    {
        MockSessions sessions = new MockTrialSession().CreateSessions();
        MockBuildHost host = MockBuildHost.Answering(new Ran(new Finished(ExitCode: 1, BuildError, Errors: "")));

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new StartCheck(sessions).ThrowIfStartFailsAsync(CreateRequest(host, SkillSet.None)));

        Assert.StartsWith(Failure, stop.Message, StringComparison.Ordinal);
        Assert.Contains(BuildError, stop.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Finished {", stop.Message, StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public async Task Assert_build_rules_above_the_trial_build_stop_before_it()
    {
        using TemporaryFolder parent = TemporaryFolder.Create("test-rules-above");
        string rules = Path.Combine(parent.Path, "Directory.Build.targets");
        TestFile.Write(rules, "<Project />");
        List<ProcessRequest> builds = [];
        MockBuildHost host = CreateRecordingHost(builds);

        StartCheck check = new StartCheck(new MockTrialSession().CreateSessions())
        {
            RulesCheckedFrom = Path.Combine(parent.Path, "below"),
        };

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(
            () => check.ThrowIfStartFailsAsync(CreateRequest(host)));

        Assert.Contains(rules, stop.Message, StringComparison.Ordinal);
        Assert.Empty(builds);
    }

    [Fact]
    public async Task Assert_a_build_at_its_time_limit_stops_and_says_so()
    {
        string message = await ReadBuildStopAsync(new Ran(new TimedOut(Output: "", Errors: "")));

        Assert.EndsWith("It reached the time limit of a build.", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_lost_build_stops_with_why_it_was_lost()
    {
        string message = await ReadBuildStopAsync(new Lost(LostSandbox));

        Assert.EndsWith($"build. {LostSandbox}", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_call_without_a_Claude_model_is_only_built()
    {
        List<ProcessRequest> builds = [];
        MockBuildHost host = CreateRecordingHost(builds);

        MockSessions sessions = new MockTrialSession().CreateSessions();

        await new StartCheck(sessions).ThrowIfStartFailsAsync(CreateRequest(host));

        Assert.Equal(["build"], Assert.Single(builds).Arguments);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public async Task Assert_each_mode_of_the_call_gets_its_own_session()
    {
        MockSessions sessions = new MockTrialSession().CreateSessions();

        await new StartCheck(sessions).ThrowIfStartFailsAsync(
            CreateRequest(MockBuildHost.Passing, SkillSet.None, SkillSet.WithoutSubagents));

        Assert.Equal(
            [SkillSet.None, SkillSet.WithoutSubagents],
            sessions.Requests.Select(request => request.Skills));
    }

    [Fact]
    public async Task Assert_only_a_mode_with_skills_gets_a_copy_with_them()
    {
        MockTrialSession session = new MockTrialSession();

        await new StartCheck(session.CreateSessions()).ThrowIfStartFailsAsync(
            CreateRequest(MockBuildHost.Passing, SkillSet.None, SkillSet.WithoutSubagents, SkillSet.Full));

        Assert.Equal([false, true, true], session.CopiesWithSkills);
    }

    [Fact]
    public void Assert_a_review_test_is_tried_without_and_with_skills_for_a_Claude_reviewer_only()
    {
        Assert.Equal(
            [SkillSet.None, SkillSet.WithoutSubagents],
            StartCheckRequest.ListTrialSkills([ModelChoice.Parse("gpt-oss:20b"), ModelChoice.Parse("haiku")]));
        Assert.Empty(StartCheckRequest.ListTrialSkills([ModelChoice.Parse("gpt-oss:20b")]));
    }

    [Fact]
    public async Task Assert_the_trial_session_is_haiku_at_low_with_5_turns_and_5_minutes()
    {
        MockSessions sessions = new MockTrialSession().CreateSessions();

        await new StartCheck(sessions).ThrowIfStartFailsAsync(CreateRequest(MockBuildHost.Passing, SkillSet.None));

        SessionRequest request = Assert.Single(sessions.Requests);
        Assert.Equal(new ModelChoice(Name: "haiku", Level: "low"), request.Model);
        Assert.Equal(TrialTurns, request.TurnsLeft);
        Assert.Equal(TrialTime, request.TimeLeft);
    }

    [Fact]
    public async Task Assert_the_trial_session_reaches_the_mock_model_without_a_proxy()
    {
        MockSessions sessions = new MockTrialSession().CreateSessions();

        await new StartCheck(sessions).ThrowIfStartFailsAsync(CreateRequest(MockBuildHost.Passing, SkillSet.None));

        IReadOnlyDictionary<string, string> variables = Assert.Single(sessions.Requests).ExtraEnvironment;
        Assert.StartsWith("http://127.0.0.1:", variables["ANTHROPIC_BASE_URL"], StringComparison.Ordinal);
        Assert.Equal("127.0.0.1", variables["NO_PROXY"]);
        Assert.Equal("127.0.0.1", variables["no_proxy"]);
    }

    [Fact]
    public async Task Assert_a_session_without_the_call_in_the_guard_log_stops()
    {
        string message = await ReadStopAsync(new MockTrialSession { IsCallMade = false });

        Assert.Contains("the guard log does not hold its Bash call", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_call_the_guard_did_not_see_stops()
    {
        string message = await ReadStopAsync(new MockTrialSession { IsCallGuarded = false });

        Assert.Contains("The guard did not see these calls", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Broken {", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_session_that_does_not_end_as_completed_stops()
    {
        string message = await ReadStopAsync(new MockTrialSession { End = "max_turns" });

        Assert.Contains(nameof(FailReason.TurnCap), message, StringComparison.Ordinal);
        Assert.DoesNotContain("ModelFailed {", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_Bash_call_that_failed_stops()
    {
        string message = await ReadStopAsync(new MockTrialSession { IsCallFailed = true });

        Assert.Contains(MockTrialSession.CallResult, message, StringComparison.Ordinal);
    }

    private Task<string> ReadBuildStopAsync(BuildRun run) =>
        ReadStopAsync(new MockTrialSession(), CreateRequest(MockBuildHost.Answering(run)));

    private Task<string> ReadStopAsync(MockTrialSession session) =>
        ReadStopAsync(session, CreateRequest(MockBuildHost.Passing, SkillSet.None));

    private static async Task<string> ReadStopAsync(MockTrialSession session, StartCheckRequest request)
    {
        StartCheck check = new StartCheck(session.CreateSessions());

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(
            () => check.ThrowIfStartFailsAsync(request));

        Assert.StartsWith(Failure, stop.Message, StringComparison.Ordinal);
        return stop.Message;
    }

    private static MockBuildHost CreateRecordingHost(List<ProcessRequest> builds) => new MockBuildHost(command =>
    {
        builds.Add(command);
        return MockBuildHost.Passing.RunAsync(command.Folder, command);
    });

    private StartCheckRequest CreateRequest(IBuildHost host, params SkillSet[] trialSkills)
    {
        ResultStore store = new ResultStore(Path.Combine(_repository.Files.Root, ResultStore.FolderName));
        Limits limits = new Limits(UsualTurns, SessionMinutes: 60, BuildMinutes: 10);
        return new StartCheckRequest(
            _repository.Files,
            _repository.ReadTicket(),
            new RunOptions(store, limits, host),
            trialSkills);
    }
}
