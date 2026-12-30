using ModelBench.Copies;
using ModelBench.Judging;

namespace ModelBench.Running;

public sealed class StageRuns(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public async Task<StageReportResult> RunAsync(StageCall call, string reportFile)
    {
        PlannedRuns plannedRuns = new PlannedRuns(runs, run, files);
        Ticket[] tickets = plannedRuns.FindStageTickets();
        ScheduledRun[] planned =
        [
            .. call.ListSetups()
                .SelectMany(setup => tickets.Select(ticket => new ScheduledRun(setup, ticket, Repeat: 1))),
        ];
        Dictionary<StageRun, RunKey> currentKeys = await plannedRuns.CreateKeysAsync(planned);
        string end = await plannedRuns.RunAndDescribeStoredNothingAsync(planned);
        IReadOnlyList<RunResult> stored = new ResultStore(resultsFolder).ReadAll();
        StageReportResult report = StageReport.Write(stored, call, currentKeys);
        StageReportResult whole = report with { Markdown = report.Markdown + end };
        await new StageRecords(resultsFolder).SaveReportAsync(reportFile, whole.Markdown);
        return whole;
    }
}
