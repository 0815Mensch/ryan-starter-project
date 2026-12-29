using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class TicketRun(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    RunOptions options)
{
    private readonly Grader _grader = new Grader(files, options.BuildHost);

    public async Task<RunKey> CreateKeyAsync(Ticket ticket, Setup setup) =>
        RunKey.Of(new RunInputs(
            Files: files,
            Ticket: ticket,
            Setup: setup,
            Models: await ResolveModelsAsync(setup),
            Limits: options.Limits,
            Place: options.BuildHost.Place,
            ContextTokens: RunInputs.ModelsOwnContext,
            RuleSources: RuleSource.ReadEmbedded()));

    public async Task<TicketRunOutcome> RunAsync(Ticket ticket, Setup setup, int repeat)
    {
        PlannedRun planned = new PlannedRun(ticket, setup, repeat, await CreateKeyAsync(ticket, setup));
        using TemporaryFolder workFolder = TemporaryFolder.Create("run");
        using TemporaryFolder guardFolder = TemporaryFolder.Create("guard");
        string runFolder = options.Store.RunFolder(ticket.Name, setup, repeat, options.BuildHost.Place);
        ResultStore.RecordWorkFolder(runFolder, workFolder.Path);
        ResultStore.RecordWorkFolder(runFolder, guardFolder.Path);
        Workspace workspace = Workspace.Create(files, ticket, workFolder);
        IReadOnlyDictionary<string, string> gitEnvironment = Git.CreateBenchEnvironment(workFolder);
        ShellWrapper wrapper = await options.BuildHost.PrepareRunAsync(ticket, workspace, gitEnvironment);
        GuardFiles guard = GuardHook.WriteSettings(guardFolder.Path, CreateShellScope(workspace, wrapper));
        SessionRequest request = CreateRequest(
            ticket,
            setup.Writer,
            await resolveModelAsync(setup.Writer),
            workspace,
            gitEnvironment);
        SessionRun run = await sessions.RunAsync(AddGuardAndNote(request, guard, wrapper));
        IReadOnlyList<string> flags =
            GuardHook.FindOutsidePaths(run.Transcript, guard.LogFile, workspace.WorkFolder, wrapper);
        return ReadOutcome(run, guard) switch
        {
            Completed => await StoreAsync(planned, run, await GradeAsync(ticket, workspace, flags)),
            ModelFailed failed => await StoreAsync(
                planned,
                run,
                new Work(workspace.DiffFromStart(), Grade.NotGraded, failed.Reason, flags)),
            UsageLimited limited => await KeepTranscriptAsync(planned, run, new Waiting(limited.ResetsAt)),
            Broken broken => await KeepTranscriptAsync(planned, run, new Stopped(broken.Reason)),
            _ => throw new UnreachableException(),
        };
    }

    private static SessionRequest AddGuardAndNote(SessionRequest request, GuardFiles guard, ShellWrapper wrapper) =>
        request with
        {
            Prompt = wrapper.PromptNote + request.Prompt,
            SettingsFile = guard.SettingsFile,
        };

    private static SessionOutcome ReadOutcome(SessionRun run, GuardFiles guard)
    {
        IReadOnlyList<string> unguarded = GuardHook.FindUnguarded(run.Transcript, guard.LogFile);
        return unguarded.Count == 0
            ? SessionOutcome.Of(run)
            : new Broken($"The guard did not see these calls: {string.Join(", ", unguarded)}");
    }

    private static ShellScope CreateShellScope(Workspace workspace, ShellWrapper wrapper) =>
        new ShellScope(
            Copy: workspace.Root,
            WorkFolder: workspace.WorkFolder,
            Skills: SkillSet.None,
            StartTree: workspace.StartTree,
            CanBuild: true,
            Wrapper: wrapper);

    private async Task<ModelIds> ResolveModelsAsync(Setup setup) =>
        new ModelIds(
            Writer: await resolveModelAsync(setup.Writer),
            Reviewer: setup.Reviewer is WithReviewer reviewer ? await resolveModelAsync(reviewer.Model) : "",
            Subagents: setup.UsesSkills ? await ResolveSubagentsAsync() : SubagentIds.None);

    private async Task<SubagentIds> ResolveSubagentsAsync() =>
        new SubagentIds(
            Opus: await resolveModelAsync(ModelChoice.Parse("opus")),
            Sonnet: await resolveModelAsync(ModelChoice.Parse("sonnet")),
            Haiku: await resolveModelAsync(ModelChoice.Parse("haiku")));

    private SessionRequest CreateRequest(
        Ticket ticket,
        ModelChoice writer,
        string exactModel,
        Workspace workspace,
        IReadOnlyDictionary<string, string> gitEnvironment)
    {
        CallLimits left = options.Limits.Left(turnsUsed: 0, timeUsed: TimeSpan.Zero);
        return new SessionRequest(
            Folder: workspace.Root,
            TempFolder: workspace.TempFolder,
            Model: writer,
            ExactModel: exactModel,
            Role: Role.Writer,
            Prompt: $"{File.ReadAllText(Path.Combine(files.BenchFolder, "writer.md")).TrimEnd()}\n\n{ticket.Text}",
            ResumeId: "",
            TurnsLeft: left.Turns,
            TimeLeft: left.Time,
            ExtraEnvironment: gitEnvironment,
            SettingsFile: "",
            Skills: SkillSet.None);
    }

    private async Task<Work> GradeAsync(Ticket ticket, Workspace workspace, IReadOnlyList<string> flags)
    {
        string diff = workspace.DiffFromStart();
        TimeSpan buildLimit = TimeSpan.FromMinutes(options.Limits.BuildMinutes);
        Grade grade = await _grader.GradeAsync(ticket, workspace, buildLimit);
        return new Work(diff, grade, flags.Count == 0 ? grade.FailReason : FailReason.OutsidePath, flags);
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
            Key: planned.Key,
            Versions: totals.Versions,
            IsPassed: work.Reason == FailReason.None,
            Reason: work.Reason,
            HasPassedHidden: work.Grade.HasPassedHidden,
            HasPassedCheck: work.Grade.HasPassedCheck,
            HasTouchedRules: work.Grade.HasTouchedRules,
            Flags: work.Flags,
            ReviewRounds: 0,
            ReviewVerdict: "",
            Turns: totals.Turns,
            Usage: totals.Usage,
            Place: options.BuildHost.Place,
            RegradedFrom: "");
    }

    private sealed record PlannedRun(Ticket Ticket, Setup Setup, int Repeat, RunKey Key);

    private sealed record Work(string Diff, Grade Grade, FailReason Reason, IReadOnlyList<string> Flags);
}

public sealed record RunOptions(ResultStore Store, Limits Limits, IBuildHost BuildHost);

public sealed record Limits(int Turns, int SessionMinutes, int BuildMinutes)
{
    public CallLimits Left(int turnsUsed, TimeSpan timeUsed) =>
        new CallLimits(
            Turns: Math.Max(0, Turns - turnsUsed),
            Time: TimeSpan.FromTicks(Math.Max(0, (TimeSpan.FromMinutes(SessionMinutes) - timeUsed).Ticks)));
}

public sealed record CallLimits(int Turns, TimeSpan Time);

public abstract record TicketRunOutcome(string Summary);

public sealed record Stored(RunResult Result) : TicketRunOutcome(
    Result.IsPassed ? "Stored as passed." : $"Stored as failed: {Result.Reason}.");

public sealed record Waiting(DateTimeOffset ResetsAt)
    : TicketRunOutcome("Usage limit reached, nothing stored.");

public sealed record Stopped(string Reason) : TicketRunOutcome($"Stopped, nothing stored: {Reason}");
