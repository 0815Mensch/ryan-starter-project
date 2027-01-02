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
        if (left.Turns == 0 || left.Time == TimeSpan.Zero)
        {
            return new ModelFailed(left.Turns == 0 ? FailReason.TurnCap : FailReason.TimeCap);
        }

        Disk.ThrowIfNoRoomForSession();
        long freeBytesBefore = Disk.ReadFreeBytes();
        bool hasSpentBefore = budget.Spent.Time > TimeSpan.Zero;
        long startedAt = Stopwatch.GetTimestamp();
        SessionRun run = await RunAsync(prompt, left);
        TimeSpan wall = Stopwatch.GetElapsedTime(startedAt);
        budget.Spent.Add(run.Turns, wall);
        bool isTooLarge = run.Process is not FilledDisk && WorkSize.IsTooLarge(place.Workspace);
        HandBackGit(run, isTooLarge);
        _next = start with { ResumeId = run.Transcript.SessionId };
        OutsideCalls outside = FindOutsideCalls(run);
        record.Add(start.Role, run, outside.Stopped, wall);
        if (outside.GotThrough.Count > 0)
        {
            return new GuardHole(outside.GotThrough);
        }

        SessionOutcome outcome = LimitSize(ReadOutcome(run, hasSpentBefore), isTooLarge);
        return outcome is ModelFailed && FindFreeBytesWhenFull(run) is long freeBytesWhenFull
            ? await JudgeFullDriveAsync(freeBytesBefore, freeBytesWhenFull)
            : outcome;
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

    private long? FindFreeBytesWhenFull(SessionRun run)
    {
        long freeBytes = run.Process is FilledDisk filled ? filled.FreeBytes : Disk.ReadFreeBytes();
        return run.Process is FilledDisk || freeBytes < Disk.FloorBytes ? freeBytes : null;
    }

    private async Task<ModelFailed> JudgeFullDriveAsync(long freeBytesBefore, long freeBytesWhenFull)
    {
        TemporaryFolder.Empty(place.Workspace.WorkFolder);
        long halfOfTheLoss = (freeBytesBefore - freeBytesWhenFull) / 2;
        return await Disk.HasFreeAgainAsync(freeBytesWhenFull + halfOfTheLoss + 1)
            ? new ModelFailed(FailReason.DiskFull)
            : throw Disk.DescribeFull();
    }

    private OutsideCalls FindOutsideCalls(SessionRun run) =>
        GuardHook.FindOutsideCalls(
            run.Transcript,
            place.Guard.LogFile,
            place.Workspace.WorkFolder,
            place.Wrapper);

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
