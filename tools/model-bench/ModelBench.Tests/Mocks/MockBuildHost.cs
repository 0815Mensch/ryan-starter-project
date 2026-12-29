using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockBuildHost(Func<ProcessRequest, Task<BuildRun>> build) : IBuildHost
{
    public static MockBuildHost Passing => Answering(new Ran(new Finished(ExitCode: 0, Output: "built", Errors: "")));

    public static MockBuildHost PassingInSandbox =>
        new MockBuildHost(command => Passing.RunAsync(command.Folder, command))
        {
            CreateWrapper = workspace => new ShellWrapper(["sandbox", workspace.Root]),
        };

    public static MockBuildHost BuildingAll => new MockBuildHost(BuildQuicklyAsync);

    public static MockBuildHost BuildingHiddenTests => BuildingOnly("dotnet");

    public static MockBuildHost BuildingCheck => BuildingOnly("sh");

    public BuildPlace Place => BuildPlace.Local;

    public Func<Workspace, ShellWrapper> CreateWrapper { get; init; } = _ => ShellWrapper.None;

    public static MockBuildHost Answering(BuildRun run) => new MockBuildHost(_ => Task.FromResult(run));

    public static Task<BuildRun> BuildQuicklyAsync(ProcessRequest command)
    {
        Dictionary<string, string> environment = PrepareQuickEnvironment(command.Environment);
        LocalBuildHost host = new LocalBuildHost(UserEnvironment.Read());
        return host.RunAsync(command.Folder, command with { Environment = environment });
    }

    public Task<ShellWrapper> PrepareRunAsync(
        Ticket ticket,
        Workspace workspace,
        IReadOnlyDictionary<string, string> gitEnvironment) =>
        Task.FromResult(CreateWrapper(workspace));

    public Task<BuildRun> RunAsync(string folder, ProcessRequest command) => build(command);

    public static Dictionary<string, string> PrepareQuickEnvironment(IReadOnlyDictionary<string, string> given)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(given)
        {
            ["UseSharedCompilation"] = "true",
            ["SharedCompilationId"] = Guid.NewGuid().ToString("N"),
        };
        foreach (string name in ClaudeCommand.TemporaryFolderVariables)
        {
            environment[name] = Path.GetTempPath();
        }

        return environment;
    }

    private static MockBuildHost BuildingOnly(string program) =>
        new MockBuildHost(command => command.FileName == program
            ? BuildQuicklyAsync(command)
            : Passing.RunAsync(command.Folder, command));
}
