using ModelBench.Copies;
using ModelBench.Judging;

namespace ModelBench.Running;

public sealed class StageRuns(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public async Task<StageReportResult> RunAsync(StageCall call)
    {
        PlannedRuns plannedRuns = new PlannedRuns(runs, run, files);
        Ticket[] tickets = plannedRuns.FindStageTickets();
        ScheduledRun[] planned =
        [
            .. call.ListSetups()
                .SelectMany(setup => tickets.Select(ticket => new ScheduledRun(setup, ticket, Repeat: 1))),
        ];
        CampaignState campaign = CampaignState.Read(files, CampaignState.HashTickets(files, tickets));
        Dictionary<StageRun, RunKey> keys = await plannedRuns.CreateKeysAsync(planned);
        IReadOnlyList<string> failed = await plannedRuns.RunAsync(planned);
        ScheduledRun[] fallback = [.. ScreenFallback.List(call, ReadCurrent(keys), tickets)];
        Dictionary<StageRun, RunKey> allKeys =
            keys.Concat(await plannedRuns.CreateKeysAsync(fallback)).ToDictionary();
        IReadOnlyList<string> failedFallback = await plannedRuns.RunAsync(fallback);
        StageReportResult report = StageReport.Write(new ResultStore(resultsFolder).ReadAll(), call, allKeys);
        string end = PlannedRuns.DescribeStoredNothing([.. failed, .. failedFallback]);
        StageReportResult whole = report with { Markdown = report.Markdown + campaign.Describe() + end };
        await new StageRecords(resultsFolder).SaveReportAsync(StageReport.FileName, whole.Markdown);
        return whole;
    }

    private RunResult[] ReadCurrent(IReadOnlyDictionary<StageRun, RunKey> keys) =>
        [.. new ResultStore(resultsFolder).ReadAll().Where(result => StageReport.IsCurrent(result, keys))];
}
