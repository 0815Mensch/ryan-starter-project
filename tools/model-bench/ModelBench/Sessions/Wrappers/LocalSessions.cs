using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions.Wrappers.Skills;

namespace ModelBench.Sessions.Wrappers;

public sealed class LocalSessions(LocalServices services) : ISessionRunner
{
    public async Task<SessionRun> RunAsync(SessionRequest request)
    {
        IWrapperLaunch launch = FindLaunch(request);
        string homeFolder = HomeFolder.EmptyUnlessResumed(request);
        ProcessRequest command = SessionGitSettings.HandIn(
            request,
            homeFolder,
            launch.Prepare(request, homeFolder));
        ProxySettings settings = new ProxySettings(
            services.ServerAddress,
            request.Model,
            request.ContextSize,
            launch.LimitRequests(request));
        string ollamaVersion = await services.Server.VersionAsync();
        LoadedModel? loaded = await TryLoadAsync(request.Model.Name);
        await using ModelProxy proxy = await ModelProxy.StartAsync(settings, services.ProxyPort);
        LocalRun run = await RunBehindAsync(proxy, request, launch, command);
        await proxy.StopAtOnceAsync();
        return run with
        {
            Loaded = run.Loaded with { ContextSize = request.ContextSize, Share = loaded?.Share },
            Seen = new ProxyRecord(proxy.FirstRequest, proxy.RequestLines, ollamaVersion),
            StartedReviews = request.Wrapper == Wrapper.ClaudeCode
                ? Transcript.Read(run.Process.Output).Reviews
                : proxy.Reviews,
        };
    }

    private async Task<LocalRun> RunBehindAsync(
        ModelProxy proxy,
        SessionRequest request,
        IWrapperLaunch launch,
        ProcessRequest command)
    {
        SandboxRun run = await services.Sandbox.RunAsync(
            new SandboxSpec(request.WorkFolder, new ProxyOnly(proxy.Address.Port)),
            command with { Stop = proxy.Ended });
        await SharedCopy.RemoveTrapsAsync(request.WorkFolder);
        return run switch
        {
            Ran ran => await ReadRunAsync(request, launch, ran.Outcome, proxy.Usage),
            Lost lost => CreateRun(
                request,
                new NotStarted(lost.Why),
                new WrapperResult(new Broken(lost.Why), SessionId: ""),
                proxy.Usage),
            _ => throw new InvalidOperationException($"Unknown end of a sandbox: {run}"),
        };
    }

    private static IWrapperLaunch FindLaunch(SessionRequest request) =>
        (request.Skills, SkillsLaunches.For(request.Wrapper)) switch
        {
            (SkillSet.None, _) => WrapperLaunches.Find(request.Wrapper),
            (_, Built built) => built.Launch,
            _ => throw new NotSupportedException($"{request.Wrapper} cannot run with skills yet."),
        };

    private async Task<LocalRun> ReadRunAsync(
        SessionRequest request,
        IWrapperLaunch launch,
        ProcessOutcome process,
        ProxyUsage usage)
    {
        WrapperResult result = launch.Read(process);
        bool isServerUp = result.Outcome is not Broken || await TryLoadAsync(request.Model.Name) is not null;
        return CreateRun(
            request,
            process,
            result with { Outcome = LocalOutcome.Of(result.Outcome, usage, isServerUp) },
            usage);
    }

    private async Task<LoadedModel?> TryLoadAsync(string model)
    {
        try
        {
            return await services.Server.LoadAsync(model);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private LocalRun CreateRun(
        SessionRequest request,
        ProcessOutcome process,
        WrapperResult result,
        ProxyUsage usage)
    {
        Transcript ofClaudeCode = Transcript.Read(request.Wrapper == Wrapper.ClaudeCode ? process.Output : "");
        Transcript transcript = CreateTranscriptWithoutToolCalls(request.Wrapper, result.SessionId);
        return new LocalRun(
            process,
            transcript with { LaunchSurface = ofClaudeCode.LaunchSurface },
            result.Outcome,
            usage,
            request.Model.Name)
        {
            LaunchDifference = LaunchSurface.DescribeDifference(ofClaudeCode, request),
        };
    }

    private Transcript CreateTranscriptWithoutToolCalls(Wrapper wrapper, string sessionId) =>
        Transcript.Read("") with
        {
            SessionId = sessionId,
            WrapperVersion = services.WrapperVersions[WrapperLaunches.Find(wrapper).Program],
        };
}

public sealed record LocalServices(
    Uri ServerAddress,
    OllamaServer Server,
    ISandbox Sandbox,
    IReadOnlyDictionary<string, string> WrapperVersions,
    int ProxyPort);

public sealed record LocalRun(
    ProcessOutcome Process,
    Transcript Transcript,
    SessionOutcome End,
    ProxyUsage Usage,
    string Model)
    : SessionRun(Process, Transcript)
{
    public LoadedModel Loaded { get; init; } = new LoadedModel(ExactId: "", ContextSize: 0);

    public ProxyRecord Seen { get; init; } = new ProxyRecord(First: null, RequestLines: [], OllamaVersion: "");

    public override int Turns => Usage.Requests;

    public IReadOnlyList<ReviewPass> StartedReviews { get; init; } = [];

    public override IReadOnlyList<ReviewPass> Reviews => StartedReviews;

    protected override SessionOutcome OwnOutcome => End;
}

public sealed class SessionsByModel(ISessionRunner claude, ISessionRunner local) : ISessionRunner
{
    public Task<SessionRun> RunAsync(SessionRequest request) =>
        request.Model.IsLocal ? local.RunAsync(request) : claude.RunAsync(request);
}
