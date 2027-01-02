using System.Net;
using System.Text;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Tests.Mocks;

internal sealed class MockLocalRun : IAsyncDisposable
{
    public const string LocalSession = "local-session";

    public const string TemplateVersion = "2.1.360";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly MockModelServer _server;

    private MockLocalRun(MockModelServer server)
    {
        _server = server;
        Sandbox = new MockSandbox(async command =>
            MockLaunch.NameMissingLists(command, await Work(new MockWrapperCall(command, FindLastProxyPort()))));
        Claude = new MockSessions(request =>
        {
            OnClaude(request);
            return MockSessions.Finish(ClaudeOutput);
        });
    }

    public required string Setup { get; init; }

    public Func<MockWrapperCall, Task<SandboxRun>> Work { get; set; } = call => call.AnswerAsync("Done.");

    public string ClaudeOutput { get; set; } = MockReviewedRun.FinishReview("claude-session", "Done.").Output;

    public Action<SessionRequest> OnClaude { get; set; } = _ => { };

    public Limits Limits { get; init; } = MockReviewedRun.UsualLimits;

    public ReviewerChoice ReviewerAfterSkills { get; set; } = new NoReviewer();

    public int ProxyPort { get; set; }

    public Func<ISandbox, ISandbox> PlaceSandbox { get; set; } = sandbox => sandbox;

    public DiskSpace Disk { get; set; } = DiskSpace.OfTemporaryFolder;

    public RepositoryFiles Repository => _repository.Files;

    public static DateTimeOffset Start { get; } = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);

    public RunOrigins Origins { get; } =
        new RunOrigins(new MockMachine(), new MockCatalog(), new MockTime(Start));

    public MockSandbox Sandbox { get; }

    public MockSessions Claude { get; }

    public string RunFolder => Store.RunFolder(
        MockRepository.TicketName,
        ModelBench.Sessions.Setup.Parse(Setup),
        repeat: 1,
        BuildPlace.Sandbox);

    public string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    public bool HasAskedTheModel => _server.Requests.Any(request => request.Path == ProxyFixture.Messages);

    public IEnumerable<string> PathsFromTheFirstCallOn =>
        _server.Requests.Select(request => request.Path).SkipWhile(path => path != ProxyFixture.Messages);

    public string SeenByTheModelServer => string.Join('\n', _server.Requests.Select(request => request.Body));

    private ResultStore Store => new ResultStore(ResultsFolder);

    public static async Task<MockLocalRun> StartAsync(string setup, params MockAnswer[] answers) =>
        new MockLocalRun(await MockModelServer.StartAsync(answers)) { Setup = setup };

    public static async Task<MockLocalRun> StartAsync(string setup, Limits limits) =>
        new MockLocalRun(await MockModelServer.StartAsync()) { Setup = setup, Limits = limits };

    public Task<TicketRunOutcome> RunAsync() => RunAsync((sessions, loadModelAsync) =>
        new TicketRun(_repository.Files, sessions, loadModelAsync, CreateOptions()).RunAsync);

    public Task<TicketRunOutcome> RunSpecAsync() => RunAsync((sessions, loadModelAsync) =>
        new SpecRun(_repository.Files, sessions, loadModelAsync, CreateOptions()).RunAsync);

    public async Task<SessionRun> RunSessionAsync(Wrapper wrapper)
    {
        using HttpClient client = new HttpClient { BaseAddress = _server.Address };
        using TemporaryFolder folder = TemporaryFolder.Create("test-session");
        SessionRequest request = new SessionRequest(
            Folder: folder.Path,
            TempFolder: folder.Path,
            Model: ModelChoice.Parse(Setup),
            ExactModel: MockModelServer.Model,
            Role: Role.Writer,
            Prompt: "Mend the shelf",
            ResumeId: "",
            TurnsLeft: Limits.Turns,
            TimeLeft: TimeSpan.FromMinutes(Limits.SessionMinutes),
            ExtraEnvironment: new Dictionary<string, string>(),
            SettingsFile: "",
            Skills: SkillSet.None)
        {
            ContextSize = MockModelServer.ContextSize,
            WorkFolder = folder.Path,
            Wrapper = wrapper,
        };
        return await CreateSessions(new OllamaServer(client)).RunAsync(request);
    }

    public async Task<ReviewTestResult> RunReviewTestAsync()
    {
        _repository.AddPlantedChanges(MockRepository.TicketName);
        WriteRepositoryInputs();
        using HttpClient client = new HttpClient { BaseAddress = _server.Address };
        OllamaServer server = new OllamaServer(client);
        ReviewTest test = new ReviewTest(new ReviewBench(
            _repository.Files,
            CreateSessions(server),
            model => LoadModelAsync(server, model),
            CreateOptions(),
            ResultsFolder,
            TimeProvider.System,
            TextWriter.Null));
        return await test.RunAsync([ModelChoice.Parse(Setup)]);
    }

    public async Task<string> WriteReportAsync()
    {
        CommandLine command = new CommandLine(
            Claude,
            MockSessions.ResolveModelAsync,
            UserEnvironment.Read(),
            TextWriter.Null);
        Assert.Equal(ExitCode.Done, await command.RunAsync(["--report"], _repository.Files.Root));
        return await File.ReadAllTextAsync(Path.Combine(ResultsFolder, "report.md"));
    }

    public async Task<RunResult> RunToResultAsync() => Assert.IsType<Stored>(await RunAsync()).Result;

    public string ReadRunFile(string name) => File.ReadAllText(Path.Combine(RunFolder, name));

    public void AddAnswer(MockAnswer answer) => _server.AddAnswer(answer);

    public ValueTask StopServerAsync() => _server.DisposeAsync();

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
        _repository.Dispose();
    }

    private async Task<TicketRunOutcome> RunAsync(
        Func<ISessionRunner, Func<ModelChoice, Task<LoadedModel>>, StartRun> create)
    {
        WriteRepositoryInputs();
        using HttpClient client = new HttpClient { BaseAddress = _server.Address };
        OllamaServer server = new OllamaServer(client);
        StartRun start = create(CreateSessions(server), model => LoadModelAsync(server, model));
        return await start(_repository.ReadTicket(), ModelBench.Sessions.Setup.Parse(Setup), repeat: 1);
    }

    private static Task<LoadedModel> LoadModelAsync(OllamaServer server, ModelChoice model) =>
        model.IsLocal ? server.LoadAsync(model.Name) : MockSessions.LoadModelAsync(model);

    private void WriteRepositoryInputs()
    {
        MockWriterPrompt.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
    }

    private RunOptions CreateOptions() =>
        new RunOptions(Store, Limits, MockBuildHost.PassingAs(BuildPlace.Sandbox))
        {
            ReviewerAfterSkills = ReviewerAfterSkills,
            Origins = Origins,
            Disk = Disk,
        };

    private SessionsByModel CreateSessions(OllamaServer server) => new SessionsByModel(
        Claude,
        new LocalSessions(new LocalServices(
            ServerAddress: _server.Address,
            Server: server,
            Sandbox: PlaceSandbox(Sandbox),
            WrapperVersions: new Dictionary<string, string>
            {
                ["claude"] = TemplateVersion,
                ["opencode"] = TemplateVersion,
            },
            ProxyPort: ProxyPort)));

    private int FindLastProxyPort() => Assert.IsType<ProxyOnly>(Sandbox.Specs[^1].Network).Port;
}

internal delegate Task<TicketRunOutcome> StartRun(Ticket ticket, ModelBench.Sessions.Setup setup, int repeat);

internal sealed record MockWrapperCall(ProcessRequest Command, int ProxyPort)
{
    public Uri ProxyAddress => new UriBuilder(Uri.UriSchemeHttp, "127.0.0.1", ProxyPort).Uri;

    public static string LocateHome(ProcessRequest command) =>
        Path.GetFullPath(Path.Combine(command.Folder, "..", "home"));

    public static void AssertNamesHomeInside(IEnumerable<ProcessRequest> commands, string variable) =>
        Assert.All(
            commands,
            command => Assert.Equal(DockerSandbox.LocateInside(LocateHome(command)), command.Environment[variable]));

    public async Task<SandboxRun> AnswerAsync(string reply)
    {
        await AskModelAsync();
        return EndWith(MockReviewedRun.Finish(MockLocalRun.LocalSession, MockModelServer.Model, reply));
    }

    public async Task<HttpStatusCode> AskModelAsync(string body = ProxyFixture.MessagesCall)
    {
        using HttpClient proxy = new HttpClient { BaseAddress = ProxyAddress };
        using StringContent call = new StringContent(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage answer = await proxy.PostAsync(
            ProxyFixture.Messages,
            call,
            TestContext.Current.CancellationToken);
        await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return answer.StatusCode;
    }

    public static SandboxRun EndWith(ProcessOutcome outcome) => new Ran(outcome);
}
