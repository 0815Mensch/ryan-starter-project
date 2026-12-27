using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockBuildHost(Func<ProcessRequest, Task<BuildRun>> build) : IBuildHost
{
    public static MockBuildHost Passing => Answering(new Ran(new Finished(ExitCode: 0, Output: "built", Errors: "")));

    public static MockBuildHost BuildingAll => new MockBuildHost(BuildQuicklyAsync);

    public static MockBuildHost BuildingHiddenTests => BuildingOnly("dotnet");

    public static MockBuildHost BuildingCheck => BuildingOnly("sh");

    public BuildPlace Place => BuildPlace.Local;

    public static MockBuildHost Answering(BuildRun run) => new MockBuildHost(_ => Task.FromResult(run));

    // A compiler that keeps running makes each build about three times as fast.
    public static Task<BuildRun> BuildQuicklyAsync(ProcessRequest command)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(command.Environment)
        {
            ["UseSharedCompilation"] = "true",
        };
        return new LocalBuildHost().RunAsync(command.Folder, command with { Environment = environment });
    }

    public Task<BuildRun> RunAsync(string folder, ProcessRequest command) => build(command);

    private static MockBuildHost BuildingOnly(string program) =>
        new MockBuildHost(command => command.FileName == program
            ? BuildQuicklyAsync(command)
            : Passing.RunAsync(command.Folder, command));
}
