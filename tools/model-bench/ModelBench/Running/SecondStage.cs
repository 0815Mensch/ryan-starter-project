using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class SecondStage(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public async Task<SecondStageResult> RunAsync(IReadOnlyList<ModelChoice> models)
    {
        StageRecords records = new StageRecords(resultsFolder);
        return records.ReadTwoBest() switch
        {
            NoPair none => new SecondStageRefused(none.Why),
            Pair best => await RunPairAsync(StageCall.WithSkills(best, models), records),
            _ => throw new UnreachableException(),
        };
    }

    private async Task<SecondStageResult> RunPairAsync(StageCall call, StageRecords records)
    {
        StageReportResult report = await new StageRuns(runs, run, files, resultsFolder).RunAsync(call);
        await records.SaveWithSkillsAsync(report);
        return new SecondStageDone(report);
    }
}

public abstract record SecondStageResult
{
    private protected SecondStageResult()
    {
    }
}

public sealed record SecondStageDone(StageReportResult Report) : SecondStageResult;

public sealed record SecondStageRefused(string Why) : SecondStageResult;
