using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SpecTestCommandTests : IDisposable
{
    private const string SecondTicket = "1-1-second";

    private const string Setup = "haiku@low+skills-continuous";

    private const string OtherSetup = "sonnet@low+skills-continuous";

    private const string Contestant = "fable@high+skills-continuous";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly MockSessions _sessions;

    private string _spec = "# The spec the session wrote";

    private Func<SessionRequest, Finished> _answer = request =>
        MockReviewedRun.Finish("spec-session", request.ExactModel, "READY");

    public SpecTestCommandTests()
    {
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
        MockSkills.AddSkilledTicket(_repository, SecondTicket);
        _sessions = new MockSessions(Work);
    }

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Theory]
    [InlineData(new string[0], new[] { SecondTicket, MockRepository.TicketName })]
    [InlineData(new[] { "--ticket", MockRepository.TicketName }, new[] { MockRepository.TicketName })]
    public async Task Assert_each_setup_runs_every_ticket_or_the_named_ones_3_times(string[] named, string[] tickets)
    {
        ExitCode exitCode = await CallAsync([Setup, OtherSetup, .. named]);

        IEnumerable<string> expected =
            from setup in new[] { Setup, OtherSetup, Contestant }
            from ticket in tickets
            from repeat in new[] { 1, 2, 3 }
            select $"spec-runs-local/{ticket}/{setup}/{repeat}/spec.md";
        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(expected.Order(StringComparer.Ordinal), ListStoredSpecs());
        Assert.Equal(expected.Count(), _sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_the_repeats_of_a_call_without_a_ticket_can_be_chosen()
    {
        ExitCode exitCode = await CallAsync([Setup, "--repeats", "1"]);

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(4, _sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_every_spec_test_also_runs_the_reference_contestant_on_the_same_tickets_and_repeats()
    {
        ExitCode exitCode = await CallAsync([Setup, "--ticket", SecondTicket, "--repeats", "2"]);

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(["haiku", "haiku", "fable", "fable"], ListWriters());
        Assert.Equal(
            [
                $"spec-runs-local/{SecondTicket}/{Contestant}/1/spec.md",
                $"spec-runs-local/{SecondTicket}/{Contestant}/2/spec.md",
                $"spec-runs-local/{SecondTicket}/{Setup}/1/spec.md",
                $"spec-runs-local/{SecondTicket}/{Setup}/2/spec.md",
            ],
            ListStoredSpecs());
    }

    [Fact]
    public async Task Assert_a_named_reference_contestant_runs_once()
    {
        ExitCode exitCode = await CallAsync([Contestant, Setup, "--ticket", SecondTicket, "--repeats", "1"]);

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(["fable", "haiku"], ListWriters());
    }

    [Fact]
    public async Task Assert_a_setup_without_skills_is_refused()
    {
        await AssertRefusedAsync("A setup without +skills is refused", Setup, "haiku");
    }

    [Theory]
    [InlineData("Name at least one setup.")]
    [InlineData("cannot be used together", Setup, "--report")]
    public async Task Assert_a_call_the_spec_test_cannot_make_is_refused(string refusal, params string[] arguments)
    {
        await AssertRefusedAsync(refusal, arguments);
    }

    [Fact]
    public async Task Assert_a_handoff_setup_runs_the_spec_test()
    {
        ExitCode exitCode = await CallAsync(["haiku@low+skills", "--ticket", SecondTicket, "--repeats", "1"]);

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(
            [
                $"spec-runs-local/{SecondTicket}/{Contestant}/1/spec.md",
                $"spec-runs-local/{SecondTicket}/haiku@low+skills/1/spec.md",
            ],
            ListStoredSpecs());
    }

    [Fact]
    public async Task Assert_a_current_spec_run_is_not_made_again()
    {
        string[] arguments = [Setup, "--ticket", MockRepository.TicketName, "--repeats", "1"];
        await CallAsync(arguments);

        ExitCode exitCode = await CallAsync(arguments);

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(2, _sessions.Requests.Count);
        Assert.Contains("Not run again", _output.ToString(), StringComparison.Ordinal);

        Ticket ticket = Ticket.Find([MockRepository.TicketName], _repository.Files.BenchFolder)[0];
        await File.AppendAllTextAsync(
            Path.Combine(ticket.Folder, "ticket.md"),
            "\nOne more line.",
            TestContext.Current.CancellationToken);
        await CallAsync(arguments);
        Assert.Equal(4, _sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_a_spec_run_that_stores_nothing_ends_the_call()
    {
        _answer = _ => MockSessions.Finish(output: "", errors: "Not logged in");

        ExitCode exitCode = await CallAsync([Setup]);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Single(_sessions.Requests);
        Assert.Contains("Not logged in", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_run_without_a_spec_is_stored_as_failed_and_the_call_goes_on()
    {
        _spec = "";

        ExitCode exitCode = await CallAsync([Setup, "--repeats", "1"]);

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(4, _sessions.Requests.Count);
        Assert.Contains("Stored as failed: NoSpec.", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(ListStoredSpecs());
    }

    [Fact]
    public async Task Assert_the_start_check_comes_before_the_first_session()
    {
        MockStartCheck check = new MockStartCheck { Failure = "The start check failed." };

        ExitCode exitCode = await CallAsync(["haiku@low+skills"], check);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Empty(_sessions.Requests);
        StartCheckRequest request = Assert.Single(check.Requests);
        Assert.Equal([SkillSet.WithoutSubagents, SkillSet.Full], request.TrialSkills);
        Assert.Equal(SecondTicket, request.Ticket.Name);
    }

    [Fact]
    public async Task Assert_the_start_check_of_a_spec_test_asks_for_no_approved_spec()
    {
        Array.ForEach(
            [.. Ticket.ReadAll(_repository.Files.BenchFolder)],
            ticket => File.Delete(ticket.SpecFile));
        MockStartCheck check = new MockStartCheck();

        ExitCode exitCode = await CallAsync([Setup, "--repeats", "1"], check);

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Single(check.Requests);
        Assert.Equal(4, _sessions.Requests.Count);
    }

    private async Task AssertRefusedAsync(string refusal, params string[] arguments)
    {
        ExitCode exitCode = await CallAsync(arguments);

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(refusal, _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    private Finished Work(SessionRequest request)
    {
        string folder = Assert.Single(Directory.GetDirectories(Path.Combine(request.Folder, "specs")));
        TestFile.Write(Path.Combine(folder, "spec.md"), _spec);
        return _answer(request);
    }

    private IEnumerable<string> ListWriters() => _sessions.Requests.Select(request => request.Model.Name);

    private IEnumerable<string> ListStoredSpecs() => Directory
        .EnumerateFiles(ResultsFolder, "spec.md", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(ResultsFolder, file).Replace('\\', '/'))
        .Order(StringComparer.Ordinal);

    private Task<ExitCode> CallAsync(string[] arguments) => CallAsync(arguments, new MockStartCheck());

    private Task<ExitCode> CallAsync(string[] arguments, IStartCheck check) =>
        new CommandLine(_sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), _output)
        {
            StartCheck = check,
        }.RunAsync(["--spec-test", .. arguments, "--builds", "local"], _repository.Files.ProjectFolder);
}
