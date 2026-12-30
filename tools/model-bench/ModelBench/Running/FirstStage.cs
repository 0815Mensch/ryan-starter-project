using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class FirstStage(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public static readonly IReadOnlyList<string> TicketNames =
        ["1-1-due-day-fee", "1-2-search-capitals", "1-3-returned-tool", "3-3-loan-limit"];

    public async Task<StageReportResult> RunAsync(
        IReadOnlyList<Wrapper> wrappers,
        IReadOnlyList<ModelChoice> models)
    {
        StageCall call = new StageCall(wrappers, models);
        PlannedRun[] planned = PlanRuns(call, FindTickets());
        Dictionary<StageRun, RunKey> currentKeys = await CreateKeysAsync(planned);
        await RunUntilOneStoresNothingAsync(planned);
        IReadOnlyList<RunResult> stored = new ResultStore(resultsFolder).ReadAll();
        StageReportResult report = StageReport.Write(stored, call, currentKeys);
        await new StageRecords(resultsFolder).SaveAsync(report);
        return report;
    }

    private static PlannedRun[] PlanRuns(StageCall call, Ticket[] tickets) =>
    [
        .. call.ListSetups()
            .SelectMany(setup => tickets.Select(ticket => new PlannedRun(setup, ticket))),
    ];

    private async Task<Dictionary<StageRun, RunKey>> CreateKeysAsync(PlannedRun[] planned)
    {
        Dictionary<StageRun, RunKey> keys = [];
        foreach (PlannedRun next in planned)
        {
            StageRun stageRun = new StageRun(Setup: next.Setup.FolderName, Ticket: next.Ticket.Name);
            keys[stageRun] = await run.CreateKeyAsync(next.Ticket, next.Setup);
        }

        return keys;
    }

    private async Task RunUntilOneStoresNothingAsync(PlannedRun[] planned)
    {
        foreach (PlannedRun next in planned)
        {
            if ((await runs.RunAsync(next.Ticket, next.Setup, repeats: 1)).Count == 0)
            {
                return;
            }
        }
    }

    private Ticket[] FindTickets()
    {
        IReadOnlyList<Ticket> tickets = Ticket.ReadAll(files.BenchFolder);
        return
        [
            .. TicketNames.Select(name => tickets.FirstOrDefault(ticket => ticket.Name == name)
                ?? throw new InvalidOperationException($"The first stage needs the ticket {name}.")),
        ];
    }

    private sealed record PlannedRun(Setup Setup, Ticket Ticket);
}

public sealed record StageCall(IReadOnlyList<Wrapper> Wrappers, IReadOnlyList<ModelChoice> Models)
{
    public IReadOnlySet<Wrapper> WithoutSubagents { get; init; } = TwoBest.WithoutSubagents;

    public static Setup CreateSetup(ModelChoice model, Wrapper wrapper) =>
        new Setup(model, new NoReviewer(), UsesSkills: false) { Wrapper = new Named(wrapper) };

    public IEnumerable<Setup> ListSetups() =>
        Models.SelectMany(model => Wrappers.Select(wrapper => CreateSetup(model, wrapper)));
}
