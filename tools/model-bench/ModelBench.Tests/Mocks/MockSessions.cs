using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockSessions(Func<SessionRequest, ProcessOutcome> work) : ISessionRunner
{
    public const string ExactModel = "claude-haiku-5-5";

    private readonly List<SessionRequest> _requests = [];

    public IReadOnlyList<SessionRequest> Requests => _requests;

    public static Task<string> ResolveModelAsync(ModelChoice model) => Task.FromResult(ExactModel);

    public static Finished ReadFixture(string name) => Finish(TranscriptTests.ReadFixture(name));

    public static Finished Finish(string output, string errors = "") =>
        new Finished(ExitCode: 1, Output: output, Errors: errors);

    public static SessionRun CreateRun(ProcessOutcome outcome) =>
        new SessionRun(outcome, Transcript.Read(outcome.Output));

    public Task<SessionRun> RunAsync(SessionRequest request)
    {
        _requests.Add(request);
        return Task.FromResult(CreateRun(work(request)));
    }
}
