using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Judging;
using ModelBench.Local;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class TicketRun
{
    private readonly RepositoryFiles _files;

    private readonly RunOptions _options;

    private readonly Grader _grader;

    private readonly RoleSessions _sessions;

    private readonly ReviewLoop _reviewLoop;

    private readonly HandoffLoop _handoffLoop;

    private readonly RunKeys _keys;

    private readonly Func<ModelChoice, Task<LoadedModel>> _loadModelAsync;

    private const string StoppedFile = "stopped.jsonl";

    private const string KeepErrorFile = "keep-error.txt";

    public TicketRun(
        RepositoryFiles files,
        ISessionRunner sessions,
        Func<ModelChoice, Task<string>> resolveClaudeAsync,
        RunOptions options)
        : this(files, sessions, model => LocalModels.ResolveAsync(model, resolveClaudeAsync), options)
    {
    }

    public TicketRun(
        RepositoryFiles files,
        ISessionRunner sessions,
        Func<ModelChoice, Task<LoadedModel>> loadModelAsync,
        RunOptions options)
    {
        _files = files;
        _options = options;
        _loadModelAsync = loadModelAsync;
        _grader = new Grader(files, options.BuildHost);
        _sessions = new RoleSessions(sessions, loadModelAsync, options);
        _reviewLoop = new ReviewLoop(files, _sessions, options);
        _handoffLoop = new HandoffLoop(files, _sessions, options);
        _keys = new RunKeys(files, loadModelAsync, options.Limits)
        {
            ReviewerAfterSkills = options.ReviewerAfterSkills,
        };
    }

    public Task<RunKey> CreateKeyAsync(Ticket ticket, Setup setup) =>
        _keys.CreateAsync(ticket, setup, _options.BuildHost.Place, SandboxRules.Of(_options.BuildHost));

    public Task<LoadedModel> LoadModelAsync(ModelChoice model) => _loadModelAsync(model);

    public async Task<TicketRunOutcome> RunAsync(Ticket ticket, Setup setup, int repeat)
    {
        PlannedRun planned = new PlannedRun(ticket, setup, repeat, await CreateKeyAsync(ticket, setup));
        string runFolder = _options.Store.RunFolder(ticket.Name, setup, repeat, _options.BuildHost.Place);
        using RunRecord record = new RunRecord(runFolder);
        TemporaryFolder folder = record.CreateFolder("run");
        Workspace workspace = Workspace.Create(_files, ticket, folder, setup.NeededCopy, StartSpec.Approved);
        SkillCopy.PointAtOriginFor(setup.Writer, workspace);
        RoleSession writer = await _sessions.OpenAsync(RoleStart.OfWriter(ticket, setup, workspace), record);
        string brief = WriterBrief.Write(_files, ticket, setup, _options.BuildHost.Place);
        SessionOutcome written = await writer.AskAsync(brief);
        ReviewOutcome reviewed = await ReviewAsync(planned, writer, written, record);
        return reviewed switch
        {
            Reviewed => await StoreAsync(planned, record, reviewed, await GradeAsync(ticket, writer, record)),
            Ended { Why: ModelFailed failed } =>
                await StoreAsync(planned, record, reviewed, DescribeUngraded(ticket, writer, failed)),
            Ended { Why: UsageLimited limited } => await KeepAsync(record, writer, new Waiting(limited.ResetsAt)),
            Ended { Why: GuardHole hole } =>
                await KeepAsync(record, writer, await KeepHoleAsync(runFolder, record, hole)),
            Ended { Why: Broken broken } => await KeepAsync(record, writer, new Stopped(broken.Reason)),
            _ => throw new UnreachableException(),
        };
    }

    private async Task<ReviewOutcome> ReviewAsync(
        PlannedRun planned,
        RoleSession writer,
        SessionOutcome written,
        RunRecord record)
    {
        Reply? reply = planned.Setup.UsesSkills ? ReplyLine.ReadFrom(written, planned.Setup.Method) : null;
        if (written is not Completed)
        {
            return new Ended(Rounds: 0, ReviewVerdict.None, written) { Reply = reply };
        }

        ReviewerChoice reviewer = planned.Setup.Method == ReviewMethod.Continuous
            ? _options.ReviewerAfterSkills
            : planned.Setup.Reviewer;
        ReviewInputs inputs = new ReviewInputs(
            planned.Ticket,
            planned.Setup with { Reviewer = reviewer },
            writer,
            _options.MaxReviews,
            record)
        {
            FirstReply = reply,
        };
        return (planned.Setup.Method, reviewer) switch
        {
            (ReviewMethod.Handoff, _) => await _handoffLoop.RunAsync(inputs),
            (_, WithReviewer) when reply is not Blocked => await _reviewLoop.RunAsync(inputs),
            _ => Reviewed.None with { Reply = reply },
        };
    }

    private async Task<Work> GradeAsync(Ticket ticket, RoleSession writer, RunRecord record)
    {
        TakenOver work = writer.HandOver();
        string diff = await record.KeepUnfinishedAsync(work.Copy);
        TimeSpan buildLimit = TimeSpan.FromMinutes(_options.Limits.BuildMinutes);
        Grade grade = await _grader.GradeAsync(ticket, work.Copy, buildLimit);
        return new Work(
            diff,
            grade with { HasTouchedRules = grade.HasTouchedRules || work.HasTouchedRules },
            grade.FailReason,
            ReadSpec(ticket, work.Copy));
    }

    private static Work DescribeUngraded(Ticket ticket, RoleSession writer, ModelFailed failed)
    {
        TakenOver work = writer.HandOver();
        return new Work(
            work.Copy.DiffFromStart(),
            Grade.NotGraded with { HasTouchedRules = work.HasTouchedRules },
            failed.Reason,
            ReadSpec(ticket, work.Copy));
    }

    private static SpecVersions ReadSpec(Ticket ticket, Workspace copy)
    {
        string written = Path.Combine(copy.Root, Ticket.LocateSpecInCopy(ticket.Name));
        return new SpecVersions(ticket.SpecText, File.Exists(written) ? File.ReadAllText(written) : null);
    }

    private async Task<Stored> StoreAsync(PlannedRun planned, RunRecord record, ReviewOutcome reviewed, Work work)
    {
        string folder = _options.Store.CreateEmptyRunFolder(
            planned.Ticket.Name,
            planned.Setup,
            planned.Repeat,
            _options.BuildHost.Place);
        await record.SaveTranscriptsAsync(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, ResultStore.ChangeFile), work.Diff);
        await File.WriteAllTextAsync(Path.Combine(folder, ResultStore.CheckLogFile), work.Grade.Log);
        RunResult result = RecordWorkflow(CreateResult(planned, record, reviewed, work), planned.Setup, record, work);
        _options.Store.Save(result);
        return new Stored(result);
    }

    private static async Task<TicketRunOutcome> KeepAsync(
        RunRecord record,
        RoleSession writer,
        TicketRunOutcome outcome)
    {
        string folder = await record.KeepTranscriptsAsync();
        await record.SaveLastTranscriptAsync(Path.Combine(folder, StoppedFile));
        try
        {
            await RunRecord.KeepChangeAsync(folder, writer.HandOver().Copy);
        }
        catch (Exception failure)
        {
            await File.WriteAllTextAsync(Path.Combine(folder, KeepErrorFile), failure.ToString());
        }

        return outcome;
    }

    private async Task<ThrownOut> KeepHoleAsync(string runFolder, RunRecord record, GuardHole hole)
    {
        await _options.Store.Holes.SaveAsync(runFolder, record, hole.Calls);
        return new ThrownOut(hole);
    }

    private static RunResult RecordWorkflow(RunResult result, Setup setup, RunRecord record, Work work)
    {
        IReadOnlyList<ReviewPass> reviews = setup.Method == ReviewMethod.Handoff
            ? record.AskedReviews
            : record.WriterReviews;
        return result with
        {
            ReviewKinds = [.. reviews.Select(review => review.Kind)],
            ReviewVerdicts = [.. reviews.Select(review => review.Verdict.ToString())],
            WorkflowFollowed = WorkflowFollowed.Of(result.Reply, work.Diff, reviews, work.Spec),
        };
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
            RegradedFrom: "",
            ServerRequests: record.Totals.ServerRequests,
            Reply: reviewed.Reply)
        {
            WallTime = record.Elapsed,
            SessionTimes = record.Totals.Times,
            OllamaVersions = record.Totals.OllamaVersions,
            FirstRequest = record.Totals.FirstRequest,
            LocalLoads = record.Totals.LocalLoads,
            LaunchSurfaces = record.Totals.LaunchSurfaces,
        };

    private sealed record PlannedRun(Ticket Ticket, Setup Setup, int Repeat, RunKey Key);

    private sealed record Work(string Diff, Grade Grade, FailReason Reason, SpecVersions Spec);
}

public sealed record RunOptions(ResultStore Store, Limits Limits, IBuildHost BuildHost)
{
    public ReviewerChoice ReviewerAfterSkills { get; init; } = new NoReviewer();

    public int MaxReviews { get; init; } = ReviewLoop.UsualMaxReviews;
}

public sealed record Limits(int Turns, int SessionMinutes, int BuildMinutes)
{
    private const int SessionTurnsWithSkills = 6;

    private const int SessionTimesWithSkills = 4;

    public Limits ForSkills() => this with
    {
        Turns = SessionTurnsWithSkills * Turns,
        SessionMinutes = SessionTimesWithSkills * SessionMinutes,
    };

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

public sealed record ThrownOut(GuardHole Hole) : TicketRunOutcome(Hole.Message);
