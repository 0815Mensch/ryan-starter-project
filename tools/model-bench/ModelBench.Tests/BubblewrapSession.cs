using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

internal sealed class BubblewrapSession : IDisposable
{
    private readonly BubblewrapFixture _fixture;

    private readonly TemporaryFolder _records = TemporaryFolder.Create("test-session");

    private readonly RunRecord _record;

    private readonly List<SessionRequest> _requests = [];

    public BubblewrapSession(BubblewrapFixture fixture)
    {
        _fixture = fixture;
        _record = new RunRecord(Path.Combine(_records.Path, "run"));
        Host = new MockBuildHost(MockBuildHost.Passing)
        {
            CreateWrapper = _ => new ShellWrapper(fixture.Words) { KeepsWorkFolder = fixture.Workspace.HasSkills },
        };
    }

    public IBuildHost Host { get; init; }

    public SessionRequest Request => Assert.Single(_requests);

    public IReadOnlyList<GuardedCall> CommandsAskedFor =>
        [.. GuardLog
            .ReadCalls(Path.Combine(Request.SettingsFile, "..", GuardHook.LogFileName))
            .Where(entry => entry.Call.Id == MockShellSession.CallId)];

    public async Task<SessionOutcome> RunAsync(params string[] commands)
    {
        MockShellSession session = new MockShellSession(_requests.Add, commands, _fixture.UserVariables);
        RoleSessions sessions = new RoleSessions(
            session,
            MockSessions.LoadModelAsync,
            new RunOptions(new ResultStore(_records.Path), MockReviewedRun.UsualLimits, Host));
        RoleStart start =
            RoleStart.OfWriter(_fixture.Ticket, Setup.Parse("haiku+skills"), _fixture.Workspace);
        RoleSession role = await sessions.OpenAsync(start, _record);
        SessionOutcome outcome = await role.AskAsync("Mend the fee.");
        Outcomes = session.CommandOutcomes;
        return outcome;
    }

    public IReadOnlyList<ProcessOutcome> Outcomes { get; private set; } = [];

    public Task<ProcessOutcome> RunAsClaudeCodeAsync(string command) => UserShell.RunAsync(
        _fixture.Copy,
        command,
        ClaudeCommand.Build(Request, _fixture.UserVariables).Environment,
        input: "");

    public void Dispose()
    {
        _record.Dispose();
        _records.Dispose();
    }
}
