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

    public DiskSpace Disk { get; init; } = DiskSpace.OfTemporaryFolder;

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

        Disk.ThrowIfBelowFloor();
        bool hasSpentBefore = budget.Spent.Time > TimeSpan.Zero;
        long startedAt = Stopwatch.GetTimestamp();
        SessionRun run = await RunAsync(prompt, left);
        TimeSpan wall = Stopwatch.GetElapsedTime(startedAt);
        budget.Spent.Add(run.Turns, wall);
        bool isTooLarge = WorkSize.IsTooLarge(place.Workspace);
        HandBackGit(run, isTooLarge);
        _next = start with { ResumeId = run.Transcript.SessionId };
        OutsideCalls outside = FindOutsideCalls(run);
        record.Add(start.Role, run, outside.Stopped, wall);
        return outside.GotThrough.Count > 0
            ? new GuardHole(outside.GotThrough)
            : LimitSize(ReadOutcome(run, hasSpentBefore), isTooLarge);
    }

    private bool HasOwnGit => place.Wrapper.KeepsWorkFolder && !start.Model.IsLocal;

    public Workspace Workspace => place.Workspace;

    public string GuardLogFile => place.Guard.LogFile;

    public TakenOver HandOver()
    {
        Disk.ThrowIfBelowFloor();
        if (WorkSize.IsTooLarge(place.Workspace))
        {
            throw new InvalidOperationException("Not taken over, the work is above the size limit.");
        }

        return start.Model.IsLocal
            ? Takeover.Create(place.Workspace, record.CreateFolder("takeover"))
            : new TakenOver(place.Workspace, HasTouchedRules: false);
    }

    private async Task<SessionRun> RunAsync(string prompt, CallLimits left)
    {
        if (HasOwnGit)
        {
            SessionGit.HandIn(place.Workspace);
        }

        return await runner.RunAsync(_next with
        {
            Prompt = _next.Prompt + prompt,
            TurnsLeft = left.Turns,
            TimeLeft = left.Time,
        });
    }

    private void HandBackGit(SessionRun run, bool isTooLarge)
    {
        if (HasOwnGit && !isTooLarge && run.Process is not FilledDisk)
        {
            SessionGit.HandBack(place.Workspace);
        }
    }

    private OutsideCalls FindOutsideCalls(SessionRun run) =>
        GuardHook.FindOutsideCalls(
            run.Transcript,
            place.Guard.LogFile,
            place.Workspace.WorkFolder,
            place.Wrapper);

    // A broken or waiting session keeps its end: it is no fault of the model.
    private static SessionOutcome LimitSize(SessionOutcome outcome, bool isTooLarge) =>
        isTooLarge && outcome is Completed or ModelFailed { Reason: not FailReason.DiskFull }
            ? new ModelFailed(FailReason.SizeLimit)
            : outcome;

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
