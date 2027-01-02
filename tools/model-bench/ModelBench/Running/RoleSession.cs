using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class RoleSession(
    ISessionRunner runner,
    SessionRequest start,
    GuardedPlace place,
    Budget budget,
    RunRecord record)
{
    private SessionRequest _next = start with { Prompt = place.Wrapper.PromptNote };

    public async Task<SessionOutcome> AskAsync(string prompt)
    {
        CallLimits left = budget.Left;
        if (left.Turns == 0)
        {
            return new ModelFailed(FailReason.TurnCap);
        }

        if (left.Time == TimeSpan.Zero)
        {
            return new ModelFailed(FailReason.TimeCap);
        }

        bool hasSpentBefore = budget.Spent.Time > TimeSpan.Zero;
        SessionGit.HandIn(place.Workspace);
        long startedAt = Stopwatch.GetTimestamp();
        SessionRun run = await runner.RunAsync(_next with
        {
            Prompt = _next.Prompt + prompt,
            TurnsLeft = left.Turns,
            TimeLeft = left.Time,
        });
        SessionGit.HandBack(place.Workspace);
        TimeSpan wall = Stopwatch.GetElapsedTime(startedAt);
        budget.Spent.Add(run.Turns, wall);
        _next = start with { ResumeId = run.Transcript.SessionId };
        OutsideCalls outside = FindOutsideCalls(run);
        record.Add(start.Role, run, outside.Stopped, wall);
        return outside.GotThrough.Count > 0
            ? new GuardHole(outside.GotThrough)
            : ReadOutcome(run, hasSpentBefore);
    }

    public Workspace Workspace => place.Workspace;

    public string GuardLogFile => place.Guard.LogFile;

    public TakenOver HandOver() =>
        start.Model.IsLocal
            ? Takeover.Create(place.Workspace, record.CreateFolder("takeover"))
            : new TakenOver(place.Workspace, HasTouchedRules: false);

    private OutsideCalls FindOutsideCalls(SessionRun run) =>
        GuardHook.FindOutsideCalls(
            run.Transcript,
            place.Guard.LogFile,
            place.Workspace.WorkFolder,
            place.Wrapper);

    private SessionOutcome ReadOutcome(SessionRun run, bool hasSpentBefore)
    {
        IReadOnlyList<string> unguarded = GuardHook.FindUnguarded(run.Transcript, place.Guard.LogFile);
        if (unguarded.Count > 0)
        {
            return new Broken($"The guard did not see these calls: {string.Join(", ", unguarded)}");
        }

        SessionOutcome outcome = run.Outcome;
        return hasSpentBefore && outcome is Broken { IsTimedOut: true }
            ? new ModelFailed(FailReason.TimeCap)
            : outcome;
    }
}
