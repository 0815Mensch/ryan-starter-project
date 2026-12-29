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
        Ticket[] tickets = FindTickets();
        Dictionary<StageRun, RunKey> currentKeys = await CreateKeysAsync(call, tickets);
        await RunUntilOneStoresNothingAsync(call, tickets);
        IReadOnlyList<RunResult> stored = new ResultStore(resultsFolder).ReadAll();
        StageReportResult report = StageReport.Write(stored, call, currentKeys);
        await new StageRecords(resultsFolder).SaveAsync(report);
        return report;
    }

    private async Task<Dictionary<StageRun, RunKey>> CreateKeysAsync(StageCall call, Ticket[] tickets)
    {
        Dictionary<StageRun, RunKey> keys = [];
        foreach ((Setup setup, Ticket ticket) in call.ListSetups()
            .SelectMany(setup => tickets.Select(ticket => (setup, ticket))))
        {
            StageRun stageRun = new StageRun(Setup: setup.FolderName, Ticket: ticket.Name);
            keys[stageRun] = await run.CreateKeyAsync(ticket, setup);
        }

        return keys;
    }

    private async Task RunUntilOneStoresNothingAsync(StageCall call, Ticket[] tickets)
    {
        foreach ((Setup setup, Ticket ticket) in call.ListSetups()
            .SelectMany(setup => tickets.Select(ticket => (setup, ticket))))
        {
            if ((await runs.RunAsync(ticket, setup, repeats: 1)).Count == 0)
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
}

public sealed record StageCall(IReadOnlyList<Wrapper> Wrappers, IReadOnlyList<ModelChoice> Models)
{
    public IReadOnlySet<Wrapper> WithoutSubagents { get; init; } = TwoBest.WithoutSubagents;

    public static Setup CreateSetup(ModelChoice model, Wrapper wrapper) =>
        new Setup(model, new NoReviewer(), UsesSkills: false) { Wrapper = new Named(wrapper) };

    public IEnumerable<Setup> ListSetups() =>
        Models.SelectMany(model => Wrappers.Select(wrapper => CreateSetup(model, wrapper)));
}
