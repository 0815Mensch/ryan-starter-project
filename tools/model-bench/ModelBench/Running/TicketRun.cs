using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class TicketRun(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    RunOptions options)
{
    private readonly Grader _grader = new Grader(files, options.BuildHost);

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
            Completed => await StoreAsync(planned, run, await GradeAsync(ticket, workspace)),
            ModelFailed failed => await StoreAsync(
                planned,
                run,
                new Work(workspace.DiffFromStart(), Grade.NotGraded, failed.Reason)),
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
            TurnsLeft: options.Limits.Turns,
            TimeLeft: TimeSpan.FromMinutes(options.Limits.SessionMinutes),
            ExtraEnvironment: gitEnvironment,
            SettingsFile: "",
            Skills: SkillSet.None);

    private async Task<Work> GradeAsync(Ticket ticket, Workspace workspace)
    {
        string diff = workspace.DiffFromStart();
        TimeSpan buildLimit = TimeSpan.FromMinutes(options.Limits.BuildMinutes);
        Grade grade = await _grader.GradeAsync(ticket, workspace, buildLimit);
        return new Work(diff, grade, grade.FailReason);
    }

    private async Task<Stored> StoreAsync(PlannedRun planned, SessionRun run, Work work)
    {
        string folder = options.Store.CreateEmptyRunFolder(
            planned.Ticket.Name,
            planned.Setup,
            planned.Repeat,
            options.BuildHost.Place);
        await File.WriteAllTextAsync(Path.Combine(folder, "transcript-1.jsonl"), run.Process.Output);
        await File.WriteAllTextAsync(Path.Combine(folder, "change.diff"), work.Diff);
        await File.WriteAllTextAsync(Path.Combine(folder, "check.log"), work.Grade.Log);
        RunResult result = CreateResult(planned, work, run.Transcript);
        options.Store.Save(result);
        return new Stored(result);
    }

    private async Task<TicketRunOutcome> KeepTranscriptAsync(
        PlannedRun planned,
        SessionRun run,
        TicketRunOutcome outcome)
    {
        string folder = options.Store.RunFolder(
            planned.Ticket.Name,
            planned.Setup,
            planned.Repeat,
            options.BuildHost.Place);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "stopped.jsonl"), run.Process.Output);
        return outcome;
    }

    private RunResult CreateResult(PlannedRun planned, Work work, Transcript transcript)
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
            IsPassed: work.Reason == FailReason.None,
            Reason: work.Reason,
            HasPassedHidden: work.Grade.HasPassedHidden,
            HasPassedCheck: work.Grade.HasPassedCheck,
            HasTouchedRules: work.Grade.HasTouchedRules,
            Flags: [],
            ReviewRounds: 0,
            ReviewVerdict: "",
            Turns: totals.Turns,
            Usage: totals.Usage,
            Place: options.BuildHost.Place,
            RegradedFrom: "");
    }

    private sealed record PlannedRun(Ticket Ticket, Setup Setup, int Repeat);

    private sealed record Work(string Diff, Grade Grade, FailReason Reason);
}

public sealed record RunOptions(ResultStore Store, Limits Limits, IBuildHost BuildHost);

public sealed record Limits(int Turns, int SessionMinutes, int BuildMinutes);

public abstract record TicketRunOutcome(string Summary);

public sealed record Stored(RunResult Result) : TicketRunOutcome(
    Result.IsPassed ? "Stored as passed." : $"Stored as failed: {Result.Reason}.");

public sealed record Waiting(DateTimeOffset ResetsAt) : TicketRunOutcome(
    ResetsAt == UsageLimited.UnknownReset
        ? "Usage limit reached, nothing stored. Claude Code did not say when it resets."
        : $"Usage limit reached, nothing stored. Start again after {ResetsAt.ToLocalTime():g}.");

public sealed record Stopped(string Reason) : TicketRunOutcome($"Stopped, nothing stored: {Reason}");
