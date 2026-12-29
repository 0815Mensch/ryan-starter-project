using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class TicketRun
{
    private readonly RepositoryFiles _files;

    private readonly Func<ModelChoice, Task<string>> _resolveModelAsync;

    private readonly RunOptions _options;

    private readonly Grader _grader;

    private readonly RoleSessions _sessions;

    private readonly ReviewLoop _reviewLoop;

    public TicketRun(
        RepositoryFiles files,
        ISessionRunner sessions,
        Func<ModelChoice, Task<string>> resolveModelAsync,
        RunOptions options)
    {
        _files = files;
        _resolveModelAsync = resolveModelAsync;
        _options = options;
        _grader = new Grader(files, options.BuildHost);
        _sessions = new RoleSessions(sessions, resolveModelAsync, options);
        _reviewLoop = new ReviewLoop(files, _sessions, options);
    }

    public async Task<RunKey> CreateKeyAsync(Ticket ticket, Setup setup) =>
        RunKey.Of(new RunInputs(
            Files: _files,
            Ticket: ticket,
            Setup: setup,
            Models: await ResolveModelsAsync(setup),
            Limits: _options.Limits,
            Place: _options.BuildHost.Place,
            ContextTokens: RunInputs.ModelsOwnContext,
            RuleSources: RuleSource.ReadEmbedded()));

    public async Task<TicketRunOutcome> RunAsync(Ticket ticket, Setup setup, int repeat)
    {
        PlannedRun planned = new PlannedRun(ticket, setup, repeat, await CreateKeyAsync(ticket, setup));
        string runFolder = _options.Store.RunFolder(ticket.Name, setup, repeat, _options.BuildHost.Place);
        using RunRecord record = new RunRecord(runFolder);
        Workspace workspace = Workspace.Create(_files, ticket, record.CreateFolder("run"));
        RoleSession writer = await _sessions.OpenAsync(
            new RoleStart(ticket, Role.Writer, setup.Writer, workspace, CanBuild: true),
            record);
        SessionOutcome written = await writer.AskAsync($"{_files.ReadPrompt("writer.md")}\n\n{ticket.Text}");
        ReviewOutcome reviewed = written is Completed
            ? await ReviewAsync(planned, writer, record)
            : new Ended(Rounds: 0, ReviewVerdict.None, written);
        return reviewed switch
        {
            Reviewed => await StoreAsync(planned, record, reviewed, await GradeAsync(ticket, writer, record)),
            Ended { Why: ModelFailed failed } =>
                await StoreAsync(planned, record, reviewed, DescribeUngraded(writer, failed)),
            Ended { Why: UsageLimited limited } =>
                await KeepTranscriptAsync(runFolder, record, new Waiting(limited.ResetsAt)),
            Ended { Why: Broken broken } =>
                await KeepTranscriptAsync(runFolder, record, new Stopped(broken.Reason)),
            _ => throw new UnreachableException(),
        };
    }

    private async Task<ReviewOutcome> ReviewAsync(PlannedRun planned, RoleSession writer, RunRecord record) =>
        planned.Setup.Reviewer is WithReviewer
            ? await _reviewLoop.RunAsync(new ReviewInputs(
                planned.Ticket,
                planned.Setup,
                writer,
                ReviewLoop.UsualMaxReviews,
                record))
            : Reviewed.None;

    private async Task<ModelIds> ResolveModelsAsync(Setup setup) =>
        new ModelIds(
            Writer: await _resolveModelAsync(setup.Writer),
            Reviewer: setup.Reviewer is WithReviewer reviewer ? await _resolveModelAsync(reviewer.Model) : "",
            Subagents: setup.UsesSkills ? await ResolveSubagentsAsync() : SubagentIds.None);

    private async Task<SubagentIds> ResolveSubagentsAsync() =>
        new SubagentIds(
            Opus: await _resolveModelAsync(ModelChoice.Parse("opus")),
            Sonnet: await _resolveModelAsync(ModelChoice.Parse("sonnet")),
            Haiku: await _resolveModelAsync(ModelChoice.Parse("haiku")));

    private async Task<Work> GradeAsync(Ticket ticket, RoleSession writer, RunRecord record)
    {
        TakenOver work = writer.HandOver();
        TimeSpan buildLimit = TimeSpan.FromMinutes(_options.Limits.BuildMinutes);
        Grade grade = await _grader.GradeAsync(ticket, work.Copy, buildLimit);
        return new Work(
            work.Copy.DiffFromStart(),
            grade with { HasTouchedRules = grade.HasTouchedRules || work.HasTouchedRules },
            record.Flags.Count == 0 ? grade.FailReason : FailReason.OutsidePath);
    }

    private static Work DescribeUngraded(RoleSession writer, ModelFailed failed)
    {
        TakenOver work = writer.HandOver();
        return new Work(
            work.Copy.DiffFromStart(),
            Grade.NotGraded with { HasTouchedRules = work.HasTouchedRules },
            failed.Reason);
    }

    private async Task<Stored> StoreAsync(PlannedRun planned, RunRecord record, ReviewOutcome reviewed, Work work)
    {
        string folder = _options.Store.CreateEmptyRunFolder(
            planned.Ticket.Name,
            planned.Setup,
            planned.Repeat,
            _options.BuildHost.Place);
        await record.SaveTranscriptsAsync(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "change.diff"), work.Diff);
        await File.WriteAllTextAsync(Path.Combine(folder, "check.log"), work.Grade.Log);
        RunResult result = CreateResult(planned, record, reviewed, work);
        _options.Store.Save(result);
        return new Stored(result);
    }

    private static async Task<TicketRunOutcome> KeepTranscriptAsync(
        string runFolder,
        RunRecord record,
        TicketRunOutcome outcome)
    {
        Directory.CreateDirectory(runFolder);
        await record.SaveLastTranscriptAsync(Path.Combine(runFolder, "stopped.jsonl"));
        return outcome;
    }

    private RunResult CreateResult(PlannedRun planned, RunRecord record, ReviewOutcome reviewed, Work work) =>
        new RunResult(
            Ticket: planned.Ticket.Name,
            Tier: planned.Ticket.Tier,
            Setup: planned.Setup.FolderName,
            Repeat: planned.Repeat,
            Key: planned.Key,
            Versions: record.Totals.Versions,
            IsPassed: work.Reason == FailReason.None,
            Reason: work.Reason,
            HasPassedHidden: work.Grade.HasPassedHidden,
            HasPassedCheck: work.Grade.HasPassedCheck,
            HasTouchedRules: work.Grade.HasTouchedRules,
            Flags: record.Flags,
            ReviewRounds: reviewed.Rounds,
            ReviewVerdict: reviewed.Verdict == ReviewVerdict.None ? "" : $"{reviewed.Verdict}",
            Turns: record.Totals.Turns,
            Usage: record.Totals.Usage,
            Place: _options.BuildHost.Place,
            RegradedFrom: "");

    private sealed record PlannedRun(Ticket Ticket, Setup Setup, int Repeat, RunKey Key);

    private sealed record Work(string Diff, Grade Grade, FailReason Reason);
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
