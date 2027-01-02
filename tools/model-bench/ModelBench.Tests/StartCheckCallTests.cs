using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class StartCheckCallTests : IAsyncLifetime
{
    private const string Failure = "The start check: a trivial project does not build.";

    private const string SecondTicket = "1-1-second";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly MockSessions _sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

    private MockModelServer _server = null!;

    public StartCheckCallTests()
    {
        MockSkills.Write(_repository.Files);
        MockWriterPrompt.Write(_repository.Files);
        MockTemplate.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
    }

    public async ValueTask InitializeAsync() => _server = await MockModelServer.StartAsync();

    public async ValueTask DisposeAsync()
    {
        _repository.Dispose();
        await _output.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Theory]
    [InlineData("haiku+skills", "--builds", "local")]
    [InlineData("--reference", "--builds", "local")]
    [InlineData("--review-test", "haiku", "--builds", "local")]
    [InlineData("--wrappers-skills", "claude", "--models", "gpt-oss:20b")]
    public async Task Assert_a_failed_start_check_stops_before_any_session(params string[] arguments)
    {
        MockStartCheck check = new MockStartCheck { Failure = Failure };

        ExitCode exitCode = await CallAsync(check, arguments);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains($"Stopped: {Failure}", _output.ToString(), StringComparison.Ordinal);
        Assert.Single(check.Requests);
        Assert.Empty(_sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_named_ticket_call_is_not_tried_without_skills()
    {
        StartCheckRequest request = await ReadRequestOfStoppedCallAsync(
            "haiku+skills", "haiku+skills-continuous", "gpt-oss:20b+skills", "--ticket", _repository.ReadTicket().Name);

        Assert.Equal([SkillSet.WithoutSubagents, SkillSet.Full], request.TrialSkills);
    }

    [Fact]
    public async Task Assert_a_ladder_call_with_a_claude_model_is_tried_without_skills_too()
    {
        StartCheckRequest request = await ReadRequestOfStoppedCallAsync("haiku+skills", "haiku+skills-continuous");

        Assert.Equal([SkillSet.WithoutSubagents, SkillSet.Full, SkillSet.None], request.TrialSkills);
    }

    [Fact]
    public async Task Assert_local_setups_get_no_trial_session()
    {
        StartCheckRequest request = await ReadRequestOfStoppedCallAsync("gpt-oss:20b+skills");

        Assert.Empty(request.TrialSkills);
    }

    [Fact]
    public async Task Assert_a_Claude_reviewer_of_a_local_writer_gets_a_trial_session()
    {
        StartCheckRequest request = await ReadRequestOfStoppedCallAsync("gpt-oss:20b/haiku+skills");

        Assert.Equal([SkillSet.WithoutSubagents, SkillSet.None], request.TrialSkills);
    }

    [Fact]
    public async Task Assert_the_start_check_of_a_review_test_gets_both_modes()
    {
        StartCheckRequest request = await ReadRequestOfStoppedCallAsync("--review-test", "haiku", "--builds", "local");

        Assert.Equal([SkillSet.None, SkillSet.WithoutSubagents], request.TrialSkills);
    }

    [Fact]
    public async Task Assert_the_start_check_of_a_local_review_test_gets_no_trial_session()
    {
        StartCheckRequest request = await ReadRequestOfStoppedCallAsync("--review-test", "gpt-oss:20b");

        Assert.Empty(request.TrialSkills);
    }

    [Fact]
    public async Task Assert_the_start_check_of_reference_is_continuous()
    {
        StartCheckRequest request = await ReadRequestOfStoppedCallAsync("--reference", "--builds", "local");

        Assert.Equal([SkillSet.Full], request.TrialSkills);
    }

    [Fact]
    public async Task Assert_the_start_check_gets_the_first_named_ticket_else_the_first()
    {
        MockSkills.AddSkilledTicket(_repository, SecondTicket);

        StartCheckRequest first = await ReadRequestOfStoppedCallAsync("haiku+skills", "--builds", "local");
        StartCheckRequest named = await ReadRequestOfStoppedCallAsync(
            "haiku+skills", "--builds", "local", "--ticket", MockRepository.TicketName);

        Assert.Equal(SecondTicket, first.Ticket.Name);
        Assert.Equal(MockRepository.TicketName, named.Ticket.Name);
    }

    [Fact]
    public async Task Assert_a_call_with_every_run_stored_is_checked_once()
    {
        string[] arguments =
            ["haiku+skills", "--builds", "local", "--ticket", MockRepository.TicketName, "--repeats", "1"];
        await CallAsync(new MockStartCheck(), arguments);
        int sessionsOfTheFirstCall = _sessions.Requests.Count;
        MockStartCheck check = new MockStartCheck();

        await CallAsync(check, arguments);

        Assert.Single(check.Requests);
        Assert.Equal(sessionsOfTheFirstCall, _sessions.Requests.Count);
    }

    [Theory]
    [InlineData("--judge")]
    [InlineData("--regrade")]
    [InlineData("--self-test", "--builds", "local")]
    [InlineData("--report")]
    [InlineData("--check-launch")]
    public async Task Assert_a_command_without_sessions_of_a_model_makes_no_start_check(params string[] arguments)
    {
        MockStartCheck check = new MockStartCheck();

        await CallAsync(check, arguments);

        Assert.Empty(check.Requests);
    }

    private async Task<StartCheckRequest> ReadRequestOfStoppedCallAsync(params string[] arguments)
    {
        MockStartCheck check = new MockStartCheck { Failure = Failure };
        await CallAsync(check, arguments);
        return Assert.Single(check.Requests);
    }

    private Task<ExitCode> CallAsync(IStartCheck check, string[] arguments) =>
        new CommandLine(_sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), _output)
        {
            StartCheck = check,
            ModelServer = _server.Address,
        }.RunAsync(arguments, _repository.Files.ProjectFolder);
}
