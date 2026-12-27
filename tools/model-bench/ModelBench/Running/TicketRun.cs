using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class TicketRun(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    ResultStore store,
    Limits limits)
{
    private const BuildPlace Place = BuildPlace.Local;

    public async Task<TicketRunOutcome> RunAsync(Ticket ticket, Setup setup, int repeat)
    {
        using TemporaryFolder workFolder = TemporaryFolder.Create("run");
        Workspace workspace = Workspace.Create(files, ticket, workFolder);
        SessionRequest request = CreateRequest(
            ticket,
            setup.Writer,
            await resolveModelAsync(setup.Writer),
            workspace,
            Git.CreateBenchEnvironment(workFolder));
        SessionRun run = await sessions.RunAsync(request);
        PlannedRun planned = new PlannedRun(ticket, setup, repeat);
        return SessionOutcome.Of(run) switch
        {
            Completed => await StoreAsync(planned, run, workspace, FailReason.None),
            ModelFailed failed => await StoreAsync(planned, run, workspace, failed.Reason),
            UsageLimited limited => await KeepTranscriptAsync(planned, run, new Waiting(limited.ResetsAt)),
            Broken broken => await KeepTranscriptAsync(planned, run, new Stopped(broken.Reason)),
            _ => throw new UnreachableException(),
        };
    }

    private SessionRequest CreateRequest(
        Ticket ticket,
        ModelChoice writer,
        string exactModel,
        Workspace workspace,
        IReadOnlyDictionary<string, string> gitEnvironment) =>
        new SessionRequest(
            Folder: workspace.Root,
            TempFolder: workspace.TempFolder,
            Model: writer,
            ExactModel: exactModel,
            Role: Role.Writer,
            Prompt: $"{File.ReadAllText(Path.Combine(files.BenchFolder, "writer.md")).TrimEnd()}\n\n{ticket.Text}",
            ResumeId: "",
            TurnsLeft: limits.Turns,
            TimeLeft: TimeSpan.FromMinutes(limits.SessionMinutes),
            ExtraEnvironment: gitEnvironment,
            SettingsFile: "",
            Skills: SkillSet.None);

    private async Task<Stored> StoreAsync(PlannedRun planned, SessionRun run, Workspace workspace, FailReason reason)
    {
        string diff = workspace.DiffFromStart();
        string folder = store.CreateEmptyRunFolder(planned.Ticket.Name, planned.Setup, planned.Repeat, Place);
        await File.WriteAllTextAsync(Path.Combine(folder, "transcript-1.jsonl"), run.Process.Output);
        await File.WriteAllTextAsync(Path.Combine(folder, "change.diff"), diff);
        RunResult result = CreateResult(planned, reason, run.Transcript);
        store.Save(result);
        return new Stored(result);
    }

    private async Task<TicketRunOutcome> KeepTranscriptAsync(
        PlannedRun planned,
        SessionRun run,
        TicketRunOutcome outcome)
    {
        string folder = store.RunFolder(planned.Ticket.Name, planned.Setup, planned.Repeat, Place);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "stopped.jsonl"), run.Process.Output);
        return outcome;
    }

    private static RunResult CreateResult(PlannedRun planned, FailReason reason, Transcript transcript)
    {
        SessionTotals totals = new SessionTotals();
        totals.Add(Role.Writer, transcript);
        return new RunResult(
            Ticket: planned.Ticket.Name,
            Tier: planned.Ticket.Tier,
            Setup: planned.Setup.FolderName,
            Repeat: planned.Repeat,
            Key: RunKey.Unknown,
            Versions: totals.Versions,
            IsPassed: false,
            Reason: reason,
            HasPassedHidden: false,
            HasPassedCheck: false,
            HasTouchedRules: false,
            Flags: [],
            ReviewRounds: 0,
            ReviewVerdict: "",
            Turns: totals.Turns,
            Usage: totals.Usage,
            Place: Place,
            RegradedFrom: "");
    }

    private sealed record PlannedRun(Ticket Ticket, Setup Setup, int Repeat);
}

public sealed record Limits(int Turns, int SessionMinutes, int BuildMinutes);

public abstract record TicketRunOutcome(string Summary);

public sealed record Stored(RunResult Result) : TicketRunOutcome(
    Result.Reason == FailReason.None ? "Stored, not graded yet." : $"Stored as failed: {Result.Reason}.");

public sealed record Waiting(DateTimeOffset ResetsAt) : TicketRunOutcome(
    ResetsAt == UsageLimited.UnknownReset
        ? "Usage limit reached, nothing stored. Claude Code did not say when it resets."
        : $"Usage limit reached, nothing stored. Start again after {ResetsAt.ToLocalTime():g}.");

public sealed record Stopped(string Reason) : TicketRunOutcome($"Stopped, nothing stored: {Reason}");
