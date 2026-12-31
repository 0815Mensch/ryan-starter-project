using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ContextSizeTests : IDisposable
{
    private const string Failure = "The start check: a trivial project does not build.";

    private const string Local = MockModelServer.Model;

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly MockSessions _sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

    private readonly MockStartCheck _startCheck = new MockStartCheck { Failure = Failure };

    public ContextSizeTests()
    {
        MockSkills.Write(_repository.Files);
        MockWriterPrompt.Write(_repository.Files);
        MockTemplate.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
        _repository.AddTicket("3-1-tool-condition");
        _repository.AddPlantedChanges(MockRepository.TicketName);
        MockReviewPrompt.Write(_repository.Files);
    }

    private string Output => _output.ToString();

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Theory]
    [InlineData($"{Local}+skills")]
    [InlineData($"{Local}+skills", "--ticket", MockRepository.TicketName)]
    [InlineData($"haiku/{Local}+skills")]
    [InlineData("--spec-test", $"{Local}+skills-continuous")]
    [InlineData("--wrappers-skills", "claude", "--models", Local)]
    [InlineData("--finals", "claude", "--models", Local)]
    [InlineData("--review-test", $"haiku,{Local}")]
    [InlineData("--rehearse", Local)]
    public async Task Assert_a_call_stops_before_any_session_when_a_local_model_has_a_small_context(
        params string[] arguments)
    {
        await using MockModelServer server = await StartServerAsync(contextSize: 63_999);

        ExitCode exitCode = await CallAsync(server.Address, arguments);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains($"{Local} (63999 tokens)", Output, StringComparison.Ordinal);
        Assert.Contains("64000", Output, StringComparison.Ordinal);
        Assert.Contains("the Ollama app's settings or with OLLAMA_CONTEXT_LENGTH", Output, StringComparison.Ordinal);
        Assert.Empty(_startCheck.Requests);
        Assert.Empty(_sessions.Requests);
        string results = Path.Combine(_repository.Files.Root, ResultStore.FolderName);
        Assert.Equal(
            [Template.LocateManifest(_repository.Files)],
            Directory.EnumerateFileSystemEntries(results, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Assert_every_local_model_with_a_small_context_is_named_once()
    {
        await using MockModelServer server = await StartServerAsync(contextSize: 32_768);

        await CallAsync(server.Address, $"{Local}+skills", $"{Local}@think/toolshed+skills");

        Assert.Contains($"{Local} (32768 tokens), toolshed (32768 tokens).", Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(64_000)]
    [InlineData(65_536)]
    public async Task Assert_a_call_runs_with_a_context_of_the_minimum_or_more(int contextSize)
    {
        await using MockModelServer server = await StartServerAsync(contextSize);

        await CallAsync(server.Address, $"{Local}+skills");

        Assert.Contains($"Stopped: {Failure}", Output, StringComparison.Ordinal);
        Assert.Single(_startCheck.Requests);
    }

    [Theory]
    [InlineData("haiku+skills", "--builds", "local", "--ticket", MockRepository.TicketName, "--repeats", "1")]
    [InlineData("--review-test", "haiku", "--builds", "local")]
    public async Task Assert_a_call_of_claude_models_asks_no_model_server(params string[] arguments)
    {
        await using MockModelServer server = await StartServerAsync(contextSize: 4096);

        await CreateCommandLine(server.Address, new MockStartCheck()).RunAsync(
            arguments,
            _repository.Files.ProjectFolder);

        Assert.Empty(server.Requests);
        Assert.NotEmpty(_sessions.Requests);
    }

    private static Task<MockModelServer> StartServerAsync(int contextSize) =>
        MockModelServer.ListenAsync(
            new MockStart(Answers: [], Port: 0, Tell: _ => { }) { LoadedContextSize = contextSize });

    private Task<ExitCode> CallAsync(Uri modelServer, params string[] arguments) =>
        CreateCommandLine(modelServer, _startCheck).RunAsync(arguments, _repository.Files.ProjectFolder);

    private CommandLine CreateCommandLine(Uri modelServer, IStartCheck startCheck) =>
        new CommandLine(_sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), _output)
        {
            ModelServer = modelServer,
            StartCheck = startCheck,
        };
}
