using System.Diagnostics;
using ModelBench.Guard;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class RoleSession(
    ISessionRunner runner,
    SessionRequest start,
    GuardedPlace place,
    Limits limits,
    RunRecord record)
{
    private SessionRequest _next = start with { Prompt = place.Wrapper.PromptNote };

    private int _turnsUsed;

    private TimeSpan _timeUsed;

    public async Task<SessionOutcome> AskAsync(string prompt)
    {
        if (_next.TurnsLeft == 0)
        {
            return new ModelFailed(FailReason.TurnCap);
        }

        if (_next.TimeLeft == TimeSpan.Zero)
        {
            return new ModelFailed(FailReason.TimeCap);
        }

        bool isResumed = _next.ResumeId.Length > 0;
        long startedAt = Stopwatch.GetTimestamp();
        SessionRun run = await runner.RunAsync(_next with { Prompt = _next.Prompt + prompt });
        TimeSpan wall = Stopwatch.GetElapsedTime(startedAt);
        _timeUsed += wall;
        _turnsUsed += run.Turns;
        CallLimits left = limits.Left(_turnsUsed, _timeUsed);
        _next = start with
        {
            ResumeId = run.Transcript.SessionId,
            TurnsLeft = left.Turns,
            TimeLeft = left.Time,
        };
        record.Add(start.Role, run, FindFlags(run), wall);
        return ReadOutcome(run, isResumed);
    }

    public TakenOver HandOver() =>
        start.Model.IsLocal
            ? Takeover.Create(place.Workspace, record.CreateFolder("takeover"))
            : new TakenOver(place.Workspace, HasTouchedRules: false);

    private IReadOnlyList<string> FindFlags(SessionRun run) =>
        GuardHook.FindOutsidePaths(
            run.Transcript,
            place.Guard.LogFile,
            place.Workspace.WorkFolder,
            place.Wrapper);

    private SessionOutcome ReadOutcome(SessionRun run, bool isResumed)
    {
        IReadOnlyList<string> unguarded = GuardHook.FindUnguarded(run.Transcript, place.Guard.LogFile);
        if (unguarded.Count > 0)
        {
            return new Broken($"The guard did not see these calls: {string.Join(", ", unguarded)}");
        }

        SessionOutcome outcome = run.Outcome;
        return isResumed && outcome is Broken { IsTimedOut: true }
            ? new ModelFailed(FailReason.TimeCap)
            : outcome;
    }
}
