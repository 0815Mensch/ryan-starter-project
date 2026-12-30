using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class SecondStage(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public Task<StageReportResult> RunAsync(IReadOnlyList<Wrapper> wrappers, IReadOnlyList<ModelChoice> models) =>
        new StageRuns(runs, run, files, resultsFolder).RunAsync(
            new StageCall(wrappers, models) { Method = ReviewMethod.Handoff },
            StageReport.SkillsFileName);
}
