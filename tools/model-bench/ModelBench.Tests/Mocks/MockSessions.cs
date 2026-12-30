using ModelBench.Guard;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockSessions(Func<SessionRequest, ProcessOutcome> work) : ISessionRunner
{
    public const string ExactModel = "claude-haiku-5-5";

    public const long ResetSeconds = 1_800_000_000;

    public static readonly string UsedUp = $$"""{"status":"rejected","resetsAt":{{ResetSeconds}}}""";

    private static readonly string[] FixturesWithCalls = ["session.jsonl", "turn-cap.jsonl", "cut-off.jsonl"];

    private readonly List<SessionRequest> _requests = [];

    public IReadOnlyList<SessionRequest> Requests => _requests;

    public static Task<string> ResolveModelAsync(ModelChoice model) => Task.FromResult(ExactModel);

    public static Task<LoadedModel> LoadModelAsync(ModelChoice model) =>
        Task.FromResult(new LoadedModel(ExactModel, RunInputs.ModelsOwnContext));

    public static Finished ReadFixture(string name) => Finish(Fixture.Read(name));

    public static Finished Finish(string output, string errors = "") =>
        new Finished(ExitCode: 1, Output: output, Errors: errors);

    public static Finished FinishWithTooManyRequests(string rateLimit) =>
        Finish(FormatRateLimit(rateLimit) + "\n" + Fixture.Read("too-many-requests.jsonl"));

    public static string FormatRateLimit(string rateLimit) =>
        $$"""{"type":"rate_limit_event","rate_limit_info":{{rateLimit}}}""";

    public static SessionRun CreateRun(ProcessOutcome outcome) =>
        new SessionRun(outcome, Transcript.Read(outcome.Output));

    public static void LogRecordedCalls(SessionRequest request)
    {
        string logFile = Path.Combine(request.SettingsFile, "..", GuardHook.LogFileName);
        IEnumerable<ToolCall> recorded =
            FixturesWithCalls.SelectMany(name => Transcript.Read(Fixture.Read(name)).ToolCalls);
        foreach (ToolCall call in recorded)
        {
            GuardLog.AppendCall(logFile, new GuardedCall(call, SessionOutputFolder: "", OutsidePaths: []));
        }
    }

    public Task<SessionRun> RunAsync(SessionRequest request)
    {
        _requests.Add(request);
        LogRecordedCalls(request);
        return Task.FromResult(SessionRun.Read(request, MockLaunch.NameMissingLists(request, work(request))));
    }
}
