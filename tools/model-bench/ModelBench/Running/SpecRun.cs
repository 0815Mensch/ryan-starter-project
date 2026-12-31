using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class SpecRun
{
    private readonly RepositoryFiles _files;

    private readonly RunOptions _options;

    private readonly RoleSessions _sessions;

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
        _keys = new RunKeys(files, loadModelAsync, options.Limits) { IsSpecTest = true };
    }

    public static string RefuseUnbuilt(IEnumerable<Setup> setups)
    {
        string[] unbuilt =
        [
            .. setups.Where(setup => setup.Method != ReviewMethod.Continuous).Select(setup => setup.FolderName),
        ];
        return unbuilt.Length == 0
            ? ""
            : $"A spec test runs only continuous workers with skills yet, not {string.Join(", ", unbuilt)}.";
    }

    public Task<RunKey> CreateKeyAsync(Ticket ticket, Setup setup) =>
        _keys.CreateAsync(ticket, setup, _options.BuildHost.Place, SandboxRules.Of(_options.BuildHost));

    public async Task<TicketRunOutcome> RunAsync(Ticket ticket, Setup setup, int repeat)
    {
        string refusal = RefuseUnbuilt([setup]);
        if (refusal.Length > 0)
        {
            throw new InvalidOperationException(refusal);
        }

        PlannedRun planned = new PlannedRun(ticket, setup, repeat, await CreateKeyAsync(ticket, setup));
        BuildPlace place = _options.BuildHost.Place;
        string runFolder = _options.Store.SpecRunFolder(ticket.Name, setup, repeat, place);
        using RunRecord record = new RunRecord(runFolder);
        TemporaryFolder folder = record.CreateFolder("run");
        Workspace workspace = Workspace.Create(_files, ticket, folder, CopyKind.WithSkills, StartSpec.Ticket);
        SkillCopy.PointAtOriginFor(setup.Writer, workspace);
        RoleSession writer = await _sessions.OpenAsync(RoleStart.OfWriter(ticket, setup, workspace), record);
        SessionOutcome written = await writer.AskAsync(WriterBrief.WriteSpec(_files, ticket, setup, place));
        return written switch
        {
            Completed or ModelFailed => await StoreAsync(planned, record, written, ReadSpec(workspace, ticket)),
            UsageLimited limited => await KeepAsync(record, writer, new Waiting(limited.ResetsAt)),
            GuardHole hole =>
                await KeepAsync(record, writer, await record.KeepHoleAsync(_options.Store.Holes, hole)),
            Broken broken => await KeepAsync(record, writer, new Stopped(broken.Reason)),
            _ => throw new UnreachableException(),
        };
    }

    private static string ReadSpec(Workspace copy, Ticket ticket)
    {
        string name = Ticket.LocateSpecInCopy(ticket.Name);
        string path = Path.Combine(copy.Root, name);

        bool isFile = copy.ListModelFiles().Contains(name, StringComparer.Ordinal)
            && !FileSystemEntries.IsLink(File.GetAttributes(path));
        return isFile ? File.ReadAllText(path) : "";
    }

    private async Task<SpecStored> StoreAsync(PlannedRun planned, RunRecord record, SessionOutcome written, string spec)
    {
        bool hasSpec = !string.IsNullOrWhiteSpace(spec);
        FailReason missing = hasSpec ? FailReason.None : FailReason.NoSpec;
        FailReason reason = written is ModelFailed failed ? failed.Reason : missing;
        SpecResult result = CreateResult(planned, record, written, reason);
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

    private SpecResult CreateResult(PlannedRun planned, RunRecord record, SessionOutcome written, FailReason reason) =>
        new SpecResult(
            Ticket: planned.Ticket.Name,
            Tier: planned.Ticket.Tier,
            Setup: planned.Setup.FolderName,
            Repeat: planned.Repeat,
            Key: planned.Key,
            Reason: reason,
            Reply: ReplyLine.ReadFrom(written, planned.Setup.Method),
            Usage: record.Totals.Usage,
            Place: _options.BuildHost.Place)
        {
            Flags = record.Flags,
            WallTime = record.Elapsed,
            SessionTimes = record.Totals.Times,
            Versions = record.Totals.Versions,
            OllamaVersions = record.Totals.OllamaVersions,
            FirstRequest = record.Totals.FirstRequest,
            LocalLoads = record.Totals.LocalLoads,
            LaunchSurfaces = record.Totals.LaunchSurfaces,
            Turns = record.Totals.Turns,
            ServerRequests = record.Totals.ServerRequests,
        };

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
