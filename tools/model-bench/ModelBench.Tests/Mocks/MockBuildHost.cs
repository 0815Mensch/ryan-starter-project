using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockBuildHost(Func<ProcessRequest, Task<BuildRun>> build) : IBuildHost
{
    public MockBuildHost(IBuildHost host)
        : this(command => host.RunAsync(command.Folder, command))
    {
    }

    public static MockBuildHost Passing => Answering(new Ran(new Finished(ExitCode: 0, Output: "built", Errors: "")));

    public static MockBuildHost PassingInSandbox =>
        new MockBuildHost(command => Passing.RunAsync(command.Folder, command))
        {
            CreateWrapper = workspace => new ShellWrapper(["sandbox", workspace.Root]),
        };

    public static MockBuildHost BuildingAll => new MockBuildHost(BuildQuicklyAsync);

    public static MockBuildHost BuildingHiddenTests => BuildingOnly("dotnet");

    public static MockBuildHost BuildingCheck => BuildingOnly("sh");

    public BuildPlace Place { get; init; } = BuildPlace.Local;

    public Func<Workspace, ShellWrapper> CreateWrapper { get; init; } = _ => ShellWrapper.None;

    public static MockBuildHost Answering(BuildRun run) => new MockBuildHost(_ => Task.FromResult(run));

    public static MockBuildHost PassingAs(BuildPlace place) =>
        new MockBuildHost(command => Passing.RunAsync(command.Folder, command)) { Place = place };

    // The compiler turns tiered compilation off, which costs seconds in a server that compiles only two projects.
    public static void StartCompilerQuickly(IDictionary<string, string> environment) =>
        environment["DOTNET_TieredCompilation"] = "1";

    public static Task<BuildRun> BuildQuicklyAsync(ProcessRequest command)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(command.Environment)
        {
            ["UseSharedCompilation"] = "true",
            ["SharedCompilationId"] = Guid.NewGuid().ToString("N"),
        };
        StartCompilerQuickly(environment);
        foreach (string name in ClaudeCommand.TemporaryFolderVariables)
        {
            environment[name] = Path.GetTempPath();
        }

        LocalBuildHost host = new LocalBuildHost(UserEnvironment.Read());
        return host.RunAsync(command.Folder, command with { Environment = environment });
    }

    public Task<ShellWrapper> PrepareRunAsync(
        Ticket ticket,
        Workspace workspace,
        IReadOnlyDictionary<string, string> gitEnvironment) =>
        Task.FromResult(CreateWrapper(workspace));

    public Task<BuildRun> RunAsync(string folder, ProcessRequest command) => build(command);

    private static MockBuildHost BuildingOnly(string program) =>
        new MockBuildHost(command => command.FileName == program
            ? BuildQuicklyAsync(command)
            : Passing.RunAsync(command.Folder, command));
}
