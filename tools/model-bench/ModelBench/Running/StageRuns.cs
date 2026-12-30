using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class StageRuns(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    private const int StoresNothingInARowToStop = 3;

    public async Task<StageReportResult> RunAsync(StageCall call)
    {
        PlannedRun[] planned = PlanRuns(call, FindTickets());
        Dictionary<StageRun, RunKey> currentKeys = await CreateKeysAsync(planned);
        StageEnd end = await RunUntilStoresNothingInARowAsync(planned);
        IReadOnlyList<RunResult> stored = new ResultStore(resultsFolder).ReadAll();
        StageReportResult report = StageReport.Write(stored, call, currentKeys);
        return report with { Markdown = report.Markdown + DescribeEnd(end) };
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

    private async Task<StageEnd> RunUntilStoresNothingInARowAsync(PlannedRun[] planned)
    {
        List<FailedRun> failed = [];
        int storedNothingInARow = 0;
        for (int index = 0; index < planned.Length; index++)
        {
            PlannedRun next = planned[index];
            TicketRunOutcome outcome = await runs.RunOnceAsync(next.Ticket, next.Setup, repeat: 1);
            if (outcome is Stored)
            {
                storedNothingInARow = 0;
                continue;
            }

            string reason = outcome.Summary.ReplaceLineEndings(" ");
            failed.Add(new FailedRun(next.Setup.FolderName, next.Ticket.Name, reason));
            storedNothingInARow++;
            if (storedNothingInARow == StoresNothingInARowToStop)
            {
                return new StageEnd(failed, NotAttempted: planned.Length - index - 1);
            }
        }

        return new StageEnd(failed, NotAttempted: 0);
    }

    private static string DescribeEnd(StageEnd end)
    {
        if (end.Failed.Count == 0)
        {
            return "";
        }

        List<string> lines = ["", "## Runs that stored nothing", ""];
        lines.AddRange(end.Failed.Select(failed => $"- {failed.Setup} on {failed.Ticket}: {failed.Outcome}"));
        if (end.NotAttempted > 0)
        {
            lines.Add("");
            lines.Add($"Runs not attempted: {end.NotAttempted}.");
        }

        return string.Join("\n", lines) + "\n";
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

    private sealed record FailedRun(string Setup, string Ticket, string Outcome);

    private sealed record StageEnd(IReadOnlyList<FailedRun> Failed, int NotAttempted);
}
