using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class SecondStage(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public async Task<StageReportResult> RunAsync(
        IReadOnlyList<Wrapper> wrappers,
        IReadOnlyList<ModelChoice> models)
    {
        StageRuns stageRuns = new StageRuns(runs, run, files, resultsFolder);
        StageReportResult report =
            await stageRuns.RunAsync(new StageCall(wrappers, models) { Method = ReviewMethod.Handoff });
        await new StageRecords(resultsFolder).SaveReportAsync(StageReport.SkillsFileName, report.Markdown);
        return report;
    }
}
