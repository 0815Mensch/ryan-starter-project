using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class StageRuns(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public async Task<StageReportResult> RunAsync(StageCall call)
    {
        PlannedRun[] planned = PlanRuns(call, FindTickets());
        Dictionary<StageRun, RunKey> currentKeys = await CreateKeysAsync(planned);
        await RunUntilOneStoresNothingAsync(planned);
        IReadOnlyList<RunResult> stored = new ResultStore(resultsFolder).ReadAll();
        return StageReport.Write(stored, call, currentKeys);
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
            .. FirstStage.TicketNames.Select(name => tickets.FirstOrDefault(ticket => ticket.Name == name)
                ?? throw new InvalidOperationException($"A stage needs the ticket {name}.")),
        ];
    }

    private sealed record PlannedRun(Setup Setup, Ticket Ticket);
}
