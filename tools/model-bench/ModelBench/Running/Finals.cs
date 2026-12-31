using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Running;

public sealed class Finals(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    private const int FewestWrappers = 2;

    private readonly PlannedRuns _plannedRuns = new PlannedRuns(runs, run, files);

    public IReadOnlySet<Wrapper> WithoutSubagents { get; init; } = TwoBest.WithoutSubagents;

    public async Task<FinalsResult> RunAsync(IReadOnlyList<Wrapper> wrappers, IReadOnlyList<ModelChoice> models)
    {
        if (wrappers.Count < FewestWrappers)
        {
            return new FinalsRefused("The finals compare wrappers: name at least two wrappers.");
        }

        Ticket[] tickets = _plannedRuns.FindStageTickets();
        ScheduledRun[] screen = [.. ListScreen(wrappers, models, tickets)];
        Dictionary<StageRun, RunKey> keys = await _plannedRuns.CreateKeysAsync(screen);
        RunResult[] screened = ReadCurrent(keys);
        string[] missing = [.. ListMissing(screen, screened)];
        return missing.Length > 0
            ? new FinalsRefused(DescribeMissing(missing))
            : await RunFinalistsAsync(Stand(wrappers, models, screened), tickets);
    }

    private static IEnumerable<ScheduledRun> ListScreen(
        IReadOnlyList<Wrapper> wrappers,
        IReadOnlyList<ModelChoice> models,
        Ticket[] tickets) =>
        from model in models
        from wrapper in wrappers
        from ticket in tickets
        select new ScheduledRun(
            StageCall.CreateSetup(model, wrapper, ReviewMethod.Handoff),
            ticket,
            Repeat: 1);

    private static IEnumerable<string> ListMissing(ScheduledRun[] screen, RunResult[] screened)
    {
        HashSet<StageRun> present =
        [
            .. screened.Where(result => result.Repeat == 1)
                .Select(result => new StageRun(Setup: result.Setup, Ticket: result.Ticket)),
        ];
        return screen
            .Where(wanted => !present.Contains(wanted.ToStageRun()))
            .Select(wanted => $"- {wanted.Setup.FolderName} on {wanted.Ticket.Name}");
    }

    private static string DescribeMissing(string[] missing) =>
        "No finalist is named while a screen result is missing or outdated. Run the screen (--wrappers-skills) "
        + "first. Missing or outdated:\n" + string.Join('\n', missing);

    private FinalsStanding Stand(
        IReadOnlyList<Wrapper> wrappers,
        IReadOnlyList<ModelChoice> models,
        RunResult[] screened)
    {
        RunResult[] first = [.. screened.Where(result => result.Repeat == 1)];
        IReadOnlyList<WrapperRuns> ordered = StageReport.Order(wrappers.Select(wrapper =>
            new WrapperRuns(wrapper, [.. first.Where(result => IsOf(result, wrapper))])));
        IReadOnlyList<Wrapper> finalists = Finalists.Choose(ordered);
        return new FinalsStanding(models, ordered, finalists, screened)
        {
            WithoutSubagents = WithoutSubagents,
            Skipped = [.. ListSkipped(models, finalists, first)],
        };
    }

    private static bool IsOf(RunResult result, Wrapper wrapper) =>
        Setup.FromFolderName(result.Setup).LocalWrapper == wrapper;

    private static IEnumerable<ModelChoice> ListSkipped(
        IReadOnlyList<ModelChoice> models,
        IReadOnlyList<Wrapper> finalists,
        RunResult[] screened)
    {
        HashSet<string> passed = [.. screened.Where(result => result.IsPassed).Select(result => result.Setup)];
        return models.Where(model => !finalists.Any(wrapper =>
            passed.Contains(StageCall.CreateSetup(model, wrapper, ReviewMethod.Handoff).FolderName)));
    }

    private async Task<FinalsResult> RunFinalistsAsync(FinalsStanding standing, Ticket[] tickets)
    {
        if (standing.Finalists.Count == 0)
        {
            return new FinalsRefused("No finalist, because no screen run of a named wrapper counted.");
        }

        Wrapper[] due = [.. standing.Finalists.Where(wrapper => IsDue(standing, wrapper))];
        if (due.Length > 0)
        {
            return new FinalsAwaitSubagents(standing.Finalists) { Due = due };
        }

        CampaignState campaign = CampaignState.Read(files, CampaignState.HashTickets(files, tickets));
        FinalsStanding sized = standing with
        {
            ContextSizes = await LoadContextSizesAsync(standing.Models),
            ScreenFellBack =
            [
                .. ScreenFallback.ListDue(
                    new StageCall(standing.Finalists, standing.Models),
                    standing.Runs,
                    tickets),
            ],
        };
        FinalsRuns ran = await RunWithFallbackAsync(sized, tickets);
        string appendix = campaign.Describe() + PlannedRuns.DescribeStoredNothing(ran.Failed);
        return await ReportAsync(Complete(ran.Standing, campaign, ran.Keys), appendix);
    }

    private async Task<FinalsRuns> RunWithFallbackAsync(FinalsStanding standing, Ticket[] tickets)
    {
        ScheduledRun[] planned = [.. ListPlanned(standing, tickets)];
        Dictionary<StageRun, RunKey> keys = await _plannedRuns.CreateKeysAsync(planned);
        IReadOnlyList<string> failed = await _plannedRuns.RunAsync(planned);
        FinalsStanding withSkills = standing with { Runs = ReadCurrent(keys) };
        FinalsStanding fellBack = withSkills with { FellBack = FinalsFallback.ListDue(withSkills) };
        ScheduledRun[] fallback = [.. FinalsFallback.ListRuns(fellBack, tickets)];
        Dictionary<StageRun, RunKey> fallbackKeys = await _plannedRuns.CreateKeysAsync(
            [.. fallback, .. ScreenFallback.ListRuns(fellBack.ScreenFellBack, tickets)]);
        IReadOnlyList<string> failedFallback = await _plannedRuns.RunAsync(fallback);
        return new FinalsRuns(fellBack, keys.Concat(fallbackKeys).ToDictionary(), [.. failed, .. failedFallback]);
    }

    private static bool IsDue(FinalsStanding standing, Wrapper wrapper) =>
        wrapper != Wrapper.ClaudeCode
        && SubagentSupport.For(wrapper) is NotBuilt
        && !standing.WithoutSubagents.Contains(wrapper);

    private static IEnumerable<ScheduledRun> ListPlanned(FinalsStanding standing, Ticket[] tickets) =>
        from wrapper in standing.Finalists
        from model in standing.Models
        from method in FinalsStanding.Methods
        from repeat in standing.ListRepeats(wrapper, model, method)
        from ticket in tickets
        select new ScheduledRun(StageCall.CreateSetup(model, wrapper, method), ticket, repeat);

    private async Task<Dictionary<ModelChoice, int>> LoadContextSizesAsync(IEnumerable<ModelChoice> models)
    {
        Dictionary<ModelChoice, int> contextSizes = [];
        foreach (ModelChoice model in models)
        {
            contextSizes[model] = (await run.LoadModelAsync(model)).ContextSize;
        }

        return contextSizes;
    }

    private FinalsStanding Complete(
        FinalsStanding standing,
        CampaignState campaign,
        Dictionary<StageRun, RunKey> keys)
    {
        RunResult[] current = ReadCurrent(keys);
        return standing with
        {
            Runs = current,
            Scores = new RunScores(files, resultsFolder).Find(current, campaign.TicketHashes),
        };
    }

    private RunResult[] ReadCurrent(Dictionary<StageRun, RunKey> keys) =>
    [
        .. new ResultStore(resultsFolder).ReadAll().Where(result =>
            result.Place == BuildPlace.Sandbox
            && keys.TryGetValue(new StageRun(Setup: result.Setup, Ticket: result.Ticket), out RunKey? key)
            && key == result.Key),
    ];

    private async Task<FinalsDone> ReportAsync(FinalsStanding standing, string appendix)
    {
        FinalsReportResult report = FinalsReport.Write(standing);
        string markdown = report.Markdown + appendix;
        StageRecords records = new StageRecords(resultsFolder);
        await records.SaveReportAsync(FinalsReport.FileName, markdown);
        if (report.Winner is Chosen chosen)
        {
            await records.SaveWinnerAsync(chosen.Value);
        }

        return new FinalsDone(markdown, standing.HasEveryRun);
    }

    private sealed record FinalsRuns(
        FinalsStanding Standing,
        Dictionary<StageRun, RunKey> Keys,
        IReadOnlyList<string> Failed);
}

public abstract record FinalsResult
{
    private protected FinalsResult()
    {
    }
}

public sealed record FinalsDone(string Markdown, bool HasEveryRun) : FinalsResult;

public sealed record FinalsRefused(string Why) : FinalsResult;

public sealed record FinalsAwaitSubagents(IReadOnlyList<Wrapper> Finalists) : FinalsResult
{
    public required IReadOnlyList<Wrapper> Due { get; init; }
}
