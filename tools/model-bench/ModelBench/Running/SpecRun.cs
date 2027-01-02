using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Local;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class SpecRun
{
    private readonly RepositoryFiles _files;

    private readonly RunOptions _options;

    private readonly RoleSessions _sessions;

    private readonly HandoffLoop _handoffLoop;

    private readonly RunKeys _keys;

    public SpecRun(
        RepositoryFiles files,
        ISessionRunner sessions,
        Func<ModelChoice, Task<LoadedModel>> loadModelAsync,
        RunOptions options)
    {
        _files = files;
        _options = options;
        _sessions = new RoleSessions(sessions, loadModelAsync, options);
        _handoffLoop = new HandoffLoop(files, _sessions, options) { IsSpecTest = true };
        _keys = new RunKeys(files, loadModelAsync, options.Limits) { IsSpecTest = true };
    }

    public string BriefAddition { get; init; } = "";

    public Func<ReviewInputs, Task<ReviewOutcome>>? ReviewAfterSkills { get; init; }

    public Task<RunKey> CreateKeyAsync(Ticket ticket, Setup setup) =>
        _keys.CreateAsync(ticket, setup, _options.BuildHost.Place, SandboxRules.Of(_options.BuildHost));

    public async Task<TicketRunOutcome> RunAsync(Ticket ticket, Setup setup, int repeat)
    {
        if (!setup.UsesSkills)
        {
            throw new InvalidOperationException($"A spec test takes only setups with skills, not {setup.FolderName}.");
        }

        PlannedRun planned = new PlannedRun(ticket, setup, repeat, await CreateKeyAsync(ticket, setup));
        BuildPlace place = _options.BuildHost.Place;
        string runFolder = _options.Store.SpecRunFolder(ticket.Name, setup, repeat, place);
        using RunRecord record = new RunRecord(runFolder) { Origin = await _options.Origins.StartAsync(setup) };
        TemporaryFolder folder = record.CreateFolder("run");
        Workspace workspace = Workspace.Create(_files, ticket, folder, CopyKind.WithSkills, StartSpec.Ticket);
        SkillCopy.PointAtOriginFor(setup.Writer, workspace);
        RoleSession writer = await _sessions.OpenAsync(RoleStart.OfWriter(ticket, setup, workspace), record);
        SessionOutcome written = await writer.AskAsync(WriteBrief(ticket, setup));
        ReviewOutcome reviewed = await ReviewAsync(planned, writer, written, record);
        return reviewed switch
        {
            Reviewed or Ended { Why: ModelFailed } =>
                await StoreAsync(planned, record, reviewed, ReadWrittenSpec(reviewed, workspace, ticket)),
            Ended { Why: UsageLimited limited } => await KeepAsync(record, writer, new Waiting(limited.ResetsAt)),
            Ended { Why: GuardHole hole } =>
                await KeepAsync(record, writer, await record.KeepHoleAsync(_options.Store.Holes, hole)),
            Ended { Why: Broken broken } => await KeepAsync(record, writer, new Stopped(broken.Reason)),
            _ => throw new UnreachableException(),
        };
    }

    // After a session that filled the drive, nothing the model wrote is read.
    private static string ReadWrittenSpec(ReviewOutcome reviewed, Workspace workspace, Ticket ticket) =>
        reviewed is Ended { Why: ModelFailed { Reason: FailReason.DiskFull } } ? "" : ReadSpec(workspace, ticket);

    private string WriteBrief(Ticket ticket, Setup setup)
    {
        string brief = WriterBrief.WriteSpec(_files, ticket, setup, _options.BuildHost.Place);
        return BriefAddition.Length == 0 ? brief : $"{brief.TrimEnd()}\n\n{BriefAddition}";
    }

    private async Task<ReviewOutcome> ReviewAsync(
        PlannedRun planned,
        RoleSession writer,
        SessionOutcome written,
        RunRecord record)
    {
        Reply reply = ReplyLine.ReadFrom(written, planned.Setup.Method);
        ReviewInputs inputs = new ReviewInputs(planned.Ticket, planned.Setup, writer, _options.MaxReviews, record)
        {
            FirstReply = reply,
        };
        return (written, planned.Setup.Method) switch
        {
            (not Completed, _) => new Ended(Rounds: 0, ReviewVerdict.None, written) { Reply = reply },
            (_, ReviewMethod.Handoff) => await _handoffLoop.RunAsync(inputs),
            _ when ReviewAfterSkills is not null => await ReviewAfterSkills(inputs),
            _ => Reviewed.None with { Reply = reply },
        };
    }

    public static string ReadSpec(Workspace copy, Ticket ticket)
    {
        string name = Ticket.LocateSpecInCopy(ticket.Name);
        string path = Path.Combine(copy.Root, name);

        bool isFile = copy.ListModelFiles().Contains(name, StringComparer.Ordinal)
            && !FileSystemEntries.IsLink(File.GetAttributes(path));
        return isFile ? File.ReadAllText(path) : "";
    }

    private async Task<SpecStored> StoreAsync(
        PlannedRun planned,
        RunRecord record,
        ReviewOutcome reviewed,
        string spec)
    {
        bool hasSpec = !string.IsNullOrWhiteSpace(spec);
        SpecResult result = CreateResult(planned, record, reviewed, hasSpec);
        string folder = _options.Store.CreateEmptySpecRunFolder(
            planned.Ticket.Name,
            planned.Setup,
            planned.Repeat,
            _options.BuildHost.Place);
        await record.SaveTranscriptsAsync(folder);
        if (hasSpec)
        {
            await File.WriteAllTextAsync(Path.Combine(folder, ResultStore.SpecFile), spec);
        }

        _options.Store.Save(result);
        return new SpecStored(result);
    }

    private SpecResult CreateResult(PlannedRun planned, RunRecord record, ReviewOutcome reviewed, bool hasSpec)
    {
        IReadOnlyList<ReviewPass> reviews = record.ReadReviews(planned.Setup.Method);
        FailReason missing = hasSpec ? FailReason.None : FailReason.NoSpec;
        return new SpecResult(
            Ticket: planned.Ticket.Name,
            Tier: planned.Ticket.Tier,
            Setup: planned.Setup.FolderName,
            Repeat: planned.Repeat,
            Key: planned.Key,
            Reason: reviewed is Ended { Why: ModelFailed failed } ? failed.Reason : missing,
            Reply: reviewed.Reply,
            Usage: record.Totals.Usage,
            Place: _options.BuildHost.Place)
        {
            Flags = record.Flags,
            ReviewKinds = [.. reviews.Select(review => review.Kind)],
            HasFinishedSpecReview = WorkflowFollowed.HasFinishedSpecReview(reviews),
            ReviewRounds = reviewed.Rounds,
            ReviewVerdict = reviewed.Verdict,
            WallTime = record.Elapsed,
            SessionTimes = record.Totals.Times,
            Versions = record.Totals.Versions,
            OllamaVersions = record.Totals.OllamaVersions,
            FirstRequest = record.Totals.FirstRequest,
            LocalLoads = record.Totals.LocalLoads,
            Origin = record.Origin,
            LaunchSurfaces = record.Totals.LaunchSurfaces,
            Turns = record.Totals.Turns,
            ServerRequests = record.Totals.ServerRequests,
        };
    }

    private static async Task<TicketRunOutcome> KeepAsync(
        RunRecord record,
        RoleSession writer,
        TicketRunOutcome outcome)
    {
        await record.KeepStoppedAsync(writer);
        return outcome;
    }

    private sealed record PlannedRun(Ticket Ticket, Setup Setup, int Repeat, RunKey Key);
}
