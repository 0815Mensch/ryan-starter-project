using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench;

public sealed class StageCommand(
    RepeatedRuns runs,
    TicketRun run,
    RepositoryFiles files,
    string resultsFolder,
    TextWriter output)
{
    public Task<ExitCode> RunAsync(StageArguments stage) => stage switch
    {
        NamedStage first => RunFirstAsync(first.Call),
        SkillsStage second => RunSecondAsync(second.Models),
        _ => throw new UnreachableException(),
    };

    private async Task<ExitCode> RunFirstAsync(StageCall call)
    {
        FirstStage firstStage = new FirstStage(runs, run, files, resultsFolder);
        return await ShowAsync(await firstStage.RunAsync(call.Wrappers, call.Models));
    }

    private async Task<ExitCode> RunSecondAsync(IReadOnlyList<ModelChoice> models)
    {
        SecondStage secondStage = new SecondStage(runs, run, files, resultsFolder);
        switch (await secondStage.RunAsync(models))
        {
            case SecondStageDone done:
                return await ShowAsync(done.Report);
            case SecondStageRefused refused:
                await output.WriteLineAsync(refused.Why);
                return ExitCode.WrongCall;
            default:
                throw new UnreachableException();
        }
    }

    private async Task<ExitCode> ShowAsync(StageReportResult report)
    {
        await output.WriteAsync(report.Markdown);
        return report.HasEveryRun ? ExitCode.Done : ExitCode.Stopped;
    }
}
