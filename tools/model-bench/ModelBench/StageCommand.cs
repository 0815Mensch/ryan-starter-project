using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions.Wrappers;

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
        ScreenStage screen => RunScreenAsync(screen.Call),
        FinalsStage finals => RunFinalsAsync(finals.Call),
        _ => throw new UnreachableException(),
    };

    private async Task<ExitCode> RunScreenAsync(StageCall call) =>
        await ShowAsync(await new StageRuns(runs, run, files, resultsFolder).RunAsync(call));

    private async Task<ExitCode> RunFinalsAsync(StageCall call)
    {
        Finals finals = new Finals(runs, run, files, resultsFolder);
        switch (await finals.RunAsync(call.Wrappers, call.Models))
        {
            case FinalsDone done:
                await output.WriteAsync(done.Markdown);
                return done.HasEveryRun ? ExitCode.Done : ExitCode.Stopped;
            case FinalsRefused refused:
                await output.WriteLineAsync(refused.Why);
                return ExitCode.WrongCall;
            case FinalsAwaitSubagents waiting:
                await output.WriteLineAsync(Describe(waiting));
                return ExitCode.Stopped;
            default:
                throw new UnreachableException();
        }
    }

    private static string Describe(FinalsAwaitSubagents waiting) =>
        $"Finalists: {string.Join(", ", waiting.Finalists.Select(WrapperNames.NameOf))}. No run is made: build "
        + "subagents, or record that there are none, for "
        + $"{string.Join(", ", waiting.Due.Select(WrapperNames.NameOf))}, then run --finals again.";

    private async Task<ExitCode> ShowAsync(StageReportResult report)
    {
        await output.WriteAsync(report.Markdown);
        return report.HasEveryRun ? ExitCode.Done : ExitCode.Stopped;
    }
}
