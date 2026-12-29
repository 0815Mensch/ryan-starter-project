using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;

namespace ModelBench.Running;

public sealed class SecondStage(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public Func<Wrapper, SkillsLaunch> FindSkillsLaunch { get; init; } = SkillsLaunches.For;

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
        string[] unbuilt =
        [
            .. call.Wrappers
                .Where(wrapper => FindSkillsLaunch(wrapper) is NotBuilt)
                .Select(WrapperNames.NameOf),
        ];
        if (unbuilt.Length > 0)
        {
            return new SecondStageRefused($"Not built yet: skills in the wrapper {string.Join(", ", unbuilt)}.");
        }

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
