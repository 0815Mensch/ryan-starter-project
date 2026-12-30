using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class MockStageRuns
{
    public static (TicketRun Run, RepeatedRuns Repeated) Create(
        RepositoryFiles files,
        MockSessions sessions,
        TimeProvider time,
        TextWriter output,
        Func<ModelChoice, Task<LoadedModel>> loadModelAsync)
    {
        RunOptions options = new RunOptions(
            new ResultStore(Path.Combine(files.Root, ResultStore.FolderName)),
            MockReviewedRun.UsualLimits,
            MockBuildHost.PassingAs(BuildPlace.Sandbox));
        TicketRun run = new TicketRun(files, sessions, loadModelAsync, options);
        return (run, new RepeatedRuns(run, options, time, output));
    }
}
