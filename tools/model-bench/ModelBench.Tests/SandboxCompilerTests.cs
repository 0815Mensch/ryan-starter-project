using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SandboxCompilerTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    // cat ends only when no program holds the output of the build any more, as sbx exec might.
    private const string BuildUntilTheOutputIsFree =
        """
        set -o pipefail
        "$@" 2>&1 | cat
        status=$?
        echo "compilers left: $(pgrep -f "pipename:$SharedCompilationId" | wc -l)"
        exit "$status"
        """;

    private readonly TemporaryFolder _work = GraderFixture.CreateWorkFolder();

    public void Dispose() => _work.Dispose();

    [Fact]
    public async Task Assert_a_compiler_that_is_left_running_does_not_hold_the_build()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "bash and pgrep are not on the PATH of Windows.");
        string copy = repository.CreateMendedCopy(_work).Root;
        SandboxBuildHost host = new SandboxBuildHost(
            repository.Files,
            new MockSandbox(BuildOnThisComputerAsync),
            MockTemplate.Usual);

        BuildRun run = await host.RunAsync(copy, CreateBuild(copy));

        Finished finished = Assert.IsType<Finished>(Assert.IsType<Grading.Ran>(run).Outcome);
        Assert.True(finished.ExitCode == 0, finished.Output);
        Assert.EndsWith("compilers left: 1\n", finished.Output, StringComparison.Ordinal);
    }

    private static async Task<SandboxRun> BuildOnThisComputerAsync(ProcessRequest command)
    {
        Dictionary<string, string> environment =
            new Dictionary<string, string>(PassedVariables.Select(UserEnvironment.Read()));
        foreach (KeyValuePair<string, string> variable in command.Environment)
        {
            environment[variable.Key] = variable.Value;
        }

        environment["SharedCompilationId"] = Guid.NewGuid().ToString("N");
        return new Sandbox.Ran(await ProcessRunner.RunAsync(command with
        {
            FileName = "bash",
            Arguments = ["-c", BuildUntilTheOutputIsFree, "bash", command.FileName, .. command.Arguments],
            Environment = environment,
        }));
    }

    private ProcessRequest CreateBuild(string copy)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(Git.CreateBenchEnvironment(_work));
        BuildServers.TurnOff(environment);
        return new ProcessRequest(
            FileName: "dotnet",
            Arguments: ["build"],
            Environment: environment,
            Folder: copy,
            Input: "",
            TimeLimit: GraderFixture.Generous);
    }
}
