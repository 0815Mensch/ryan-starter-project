using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Running;

public sealed class Finals(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    private const int FewestWrappers = 2;

    private static readonly ReviewMethod[] ScreenMethods = [ReviewMethod.WithoutSkills, ReviewMethod.Handoff];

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
            : await RunFinalistsAsync(Stand(wrappers, models, screened), tickets, keys);
    }

    private static IEnumerable<ScheduledRun> ListScreen(
        IReadOnlyList<Wrapper> wrappers,
        IReadOnlyList<ModelChoice> models,
        Ticket[] tickets) =>
        from model in models
        from wrapper in wrappers
        from method in ScreenMethods
        from ticket in tickets
        select new ScheduledRun(StageCall.CreateSetup(model, wrapper, method), ticket, Repeat: 1);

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
        "No finalist is named while a screen result is missing or outdated. Run the screen (--wrappers and "
        + "--wrappers-skills) first. Missing or outdated:\n" + string.Join('\n', missing);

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

    private static IEnumerable<SkippedHalf> ListSkipped(
        IReadOnlyList<ModelChoice> models,
        IReadOnlyList<Wrapper> finalists,
        RunResult[] screened)
    {
        HashSet<string> passed = [.. screened.Where(result => result.IsPassed).Select(result => result.Setup)];
        return
            from model in models
            from half in ScreenMethods
            where !finalists.Any(wrapper => passed.Contains(StageCall.CreateSetup(model, wrapper, half).FolderName))
            select new SkippedHalf(model, half);
    }

    private async Task<FinalsResult> RunFinalistsAsync(
        FinalsStanding standing,
        Ticket[] tickets,
        Dictionary<StageRun, RunKey> screenKeys)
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

        ScheduledRun[] planned = [.. ListPlanned(standing, tickets)];
        Dictionary<StageRun, RunKey> keys = await _plannedRuns.CreateKeysAsync(planned);
        foreach ((StageRun screened, RunKey key) in screenKeys)
        {
            keys.TryAdd(screened, key);
        }

        string end = await _plannedRuns.RunUntilStoresNothingInARowAsync(planned);
        return await ReportAsync(await CompleteAsync(standing, tickets, keys), end);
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

    private async Task<FinalsStanding> CompleteAsync(
        FinalsStanding standing,
        Ticket[] tickets,
        Dictionary<StageRun, RunKey> keys)
    {
        RunResult[] current = ReadCurrent(keys);
        Dictionary<string, string> ticketKeys =
            tickets.ToDictionary(ticket => ticket.Name, ticket => RunKey.HashTicket(files, ticket));
        Dictionary<ModelChoice, int> contextSizes = [];
        foreach (ModelChoice model in standing.Models)
        {
            contextSizes[model] = (await run.LoadModelAsync(model)).ContextSize;
        }

        return standing with
        {
            Runs = current,
            Scores = new RunScores(files, resultsFolder).Find(current, ticketKeys),
            ContextSizes = contextSizes,
        };
    }

    private RunResult[] ReadCurrent(Dictionary<StageRun, RunKey> keys) =>
    [
        .. new ResultStore(resultsFolder).ReadAll().Where(result =>
            result.Place == BuildPlace.Sandbox
            && keys.TryGetValue(new StageRun(Setup: result.Setup, Ticket: result.Ticket), out RunKey? key)
            && key == result.Key),
    ];

    private async Task<FinalsDone> ReportAsync(FinalsStanding standing, string end)
    {
        FinalsReportResult report = FinalsReport.Write(standing);
        string markdown = report.Markdown + end;
        StageRecords records = new StageRecords(resultsFolder);
        await records.SaveReportAsync(FinalsReport.FileName, markdown);
        if (report.WithoutSkills is Chosen withoutSkills)
        {
            await records.SaveWinnerAsync(StageRecords.WinnerFile, withoutSkills.Value);
        }

        if (report.WithSkills is Chosen withSkills)
        {
            await records.SaveWinnerAsync(StageRecords.SkillsWinnerFile, withSkills.Value);
        }

        return new FinalsDone(markdown, standing.HasEveryRun);
    }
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
