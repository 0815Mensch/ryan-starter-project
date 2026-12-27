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
        string runFolder = store.CreateEmptyRunFolder(ticket.Name, setup, repeat, Place);
        using TemporaryFolder workFolder = TemporaryFolder.Create("run");
        Workspace workspace = Workspace.Create(files, ticket, workFolder);
        SessionRequest request = CreateRequest(
            ticket,
            setup.Writer,
            await resolveModelAsync(setup.Writer),
            workspace,
            Git.CreateBenchEnvironment(workFolder));
        SessionRun run = await sessions.RunAsync(request);
        await File.WriteAllTextAsync(Path.Combine(runFolder, "transcript-1.jsonl"), run.Process.Output);
        return SessionOutcome.Of(run) switch
        {
            Completed => await StoreAsync(FailReason.None),
            ModelFailed failed => await StoreAsync(failed.Reason),
            UsageLimited limited => new Waiting(limited.ResetsAt),
            Broken broken => new Stopped(broken.Reason),
            _ => throw new UnreachableException(),
        };

        async Task<Stored> StoreAsync(FailReason reason)
        {
            await File.WriteAllTextAsync(Path.Combine(runFolder, "change.diff"), workspace.DiffFromStart());
            RunResult result = CreateResult(ticket, setup, repeat, reason, run.Transcript);
            store.Save(result);
            return new Stored(result);
        }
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

    private static RunResult CreateResult(
        Ticket ticket,
        Setup setup,
        int repeat,
        FailReason reason,
        Transcript transcript)
    {
        SessionTotals totals = new SessionTotals();
        totals.Add(Role.Writer, transcript);
        return new RunResult(
            Ticket: ticket.Name,
            Tier: ticket.Tier,
            Setup: setup.FolderName,
            Repeat: repeat,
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
