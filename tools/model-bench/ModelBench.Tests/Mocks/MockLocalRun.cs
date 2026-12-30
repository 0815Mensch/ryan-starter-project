using System.Net;
using System.Text;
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
        Sandbox = new MockSandbox(async command => await Work(new MockWrapperCall(command, FindLastProxyPort())));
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

    public MockSandbox Sandbox { get; }

    public MockSessions Claude { get; }

    public string RunFolder => Store.RunFolder(
        MockRepository.TicketName,
        ModelBench.Sessions.Setup.Parse(Setup),
        repeat: 1,
        BuildPlace.Sandbox);

    private ResultStore Store => new ResultStore(Path.Combine(_repository.Files.Root, ResultStore.FolderName));

    public static async Task<MockLocalRun> StartAsync(string setup, params MockAnswer[] answers) =>
        new MockLocalRun(await MockModelServer.StartAsync(answers)) { Setup = setup };

    public static async Task<MockLocalRun> StartAsync(string setup, Limits limits) =>
        new MockLocalRun(await MockModelServer.StartAsync()) { Setup = setup, Limits = limits };

    public async Task<TicketRunOutcome> RunAsync()
    {
        MockWriterPrompt.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
        using HttpClient client = new HttpClient { BaseAddress = _server.Address };
        OllamaServer server = new OllamaServer(client);
        LocalSessions local = new LocalSessions(new LocalServices(
            ServerAddress: _server.Address,
            Server: server,
            Sandbox: Sandbox,
            WrapperVersions: new Dictionary<string, string>
            {
                ["claude"] = TemplateVersion,
                ["opencode"] = TemplateVersion,
            },
            ProxyPort: ProxyPort));
        TicketRun run = new TicketRun(
            _repository.Files,
            new SessionsByModel(Claude, local),
            model => model.IsLocal ? server.LoadAsync(model.Name) : MockSessions.LoadModelAsync(model),
            new RunOptions(Store, Limits, MockBuildHost.PassingAs(BuildPlace.Sandbox))
            {
                ReviewerAfterSkills = ReviewerAfterSkills,
            });
        return await run.RunAsync(_repository.ReadTicket(), ModelBench.Sessions.Setup.Parse(Setup), repeat: 1);
    }

    public async Task<RunResult> RunToResultAsync() => Assert.IsType<Stored>(await RunAsync()).Result;

    public string ReadRunFile(string name) => File.ReadAllText(Path.Combine(RunFolder, name));

    public ValueTask StopServerAsync() => _server.DisposeAsync();

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
        _repository.Dispose();
    }

    private int FindLastProxyPort() => Assert.IsType<ProxyOnly>(Sandbox.Specs[^1].Network).Port;
}

internal sealed record MockWrapperCall(ProcessRequest Command, int ProxyPort)
{
    public async Task<SandboxRun> AnswerAsync(string reply)
    {
        await AskModelAsync();
        return EndWith(MockReviewedRun.Finish(MockLocalRun.LocalSession, MockModelServer.Model, reply));
    }

    public async Task<HttpStatusCode> AskModelAsync(string body = ProxyFixture.MessagesCall)
    {
        using HttpClient proxy = new HttpClient
        {
            BaseAddress = new UriBuilder(Uri.UriSchemeHttp, "127.0.0.1", ProxyPort).Uri,
        };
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
