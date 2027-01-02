using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SandboxBuildHostTests : IDisposable
{
    private const string ChangedLockFile = "src/Toolshed/packages.lock.json";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-sandbox-host");

    public void Dispose()
    {
        _repository.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task Assert_a_build_shares_only_its_folder_and_has_the_proxy_port_denied()
    {
        MockSandbox sandbox = MockSandbox.EndingWith(exitCode: 0, output: "built");
        SandboxBuildHost host = CreateHost(sandbox);

        BuildRun run = await host.RunAsync(_folder.Path, CreateRequest());

        Assert.Equal(new Grading.Ran(new Finished(ExitCode: 0, Output: "built", Errors: "")), run);
        Assert.Equal([new SandboxSpec(_folder.Path, new None(DeniedPort: 11500))], sandbox.Specs);
        Assert.Equal(BuildPlace.Sandbox, host.Place);
    }

    [Fact]
    public async Task Assert_a_warning_of_a_run_that_ran_reaches_the_build()
    {
        SandboxBuildHost host = CreateHost(
            MockSandbox.Answering(
                new Sandbox.Ran(new Finished(ExitCode: 0, Output: "built", Errors: ""), Warning: "did not answer")));

        BuildRun run = await host.RunAsync(_folder.Path, CreateRequest());

        Assert.Equal(
            new Grading.Ran(new Finished(ExitCode: 0, Output: "built", Errors: ""), Warning: "did not answer"),
            run);
    }

    [Fact]
    public async Task Assert_a_lost_sandbox_is_a_lost_build()
    {
        SandboxBuildHost host = CreateHost(MockSandbox.Answering(new Sandbox.Lost("no sbx")));

        Assert.Equal(new Grading.Lost("no sbx"), await host.RunAsync(_folder.Path, CreateRequest()));
    }

    [Fact]
    public async Task Assert_a_build_gets_the_git_settings_and_temporary_folder_that_are_inside()
    {
        MockSandbox sandbox = MockSandbox.EndingWith(exitCode: 0, output: "");
        ProcessRequest request = CreateRequest();

        await CreateHost(sandbox).RunAsync(_folder.Path, request);

        IReadOnlyDictionary<string, string> environment = Assert.Single(sandbox.Commands).Environment;
        Assert.Equal("/tmp", environment["TMPDIR"]);
        Assert.Equal("oak", environment["SHELF"]);
        Assert.Equal("/dev/null", environment["GIT_CONFIG_GLOBAL"]);
        Assert.Equal(
            "input\n",
            Git.Run(_folder.Path, SelectWithoutFiles(environment), "config", "--get", "core.autocrlf"));
    }

    [Fact]
    public async Task Assert_a_build_shares_the_compiler_but_no_build_nodes()
    {
        MockSandbox sandbox = MockSandbox.EndingWith(exitCode: 0, output: "");
        ProcessRequest request = CreateRequest();
        Dictionary<string, string> withoutServers = new Dictionary<string, string>(request.Environment);
        BuildServers.TurnOff(withoutServers);

        await CreateHost(sandbox).RunAsync(_folder.Path, request with { Environment = withoutServers });

        IReadOnlyDictionary<string, string> environment = Assert.Single(sandbox.Commands).Environment;
        Assert.Equal("true", environment["UseSharedCompilation"]);
        Assert.Equal("1", environment["MSBUILDDISABLENODEREUSE"]);
    }

    [Fact]
    public async Task Assert_the_start_of_a_ticket_is_built_once()
    {
        MockSandbox sandbox = MockSandbox.EndingWith(exitCode: 0, output: "");
        SandboxBuildHost host = CreateHost(sandbox);

        Assert.Equal(ShellWrapper.None, await PrepareAsync(host));
        await PrepareAsync(host);

        Assert.Equal(["build"], Assert.Single(sandbox.Commands).Arguments);
    }

    [Theory]
    [InlineData("tools/model-bench/project/" + ChangedLockFile)]
    [InlineData("Directory.Build.props")]
    public async Task Assert_a_changed_lock_file_or_build_rule_checks_again(string file)
    {
        MockSandbox sandbox = MockSandbox.EndingWith(exitCode: 0, output: "");
        SandboxBuildHost host = CreateHost(sandbox);
        await PrepareAsync(host);
        TestFile.Write(Path.Combine(_repository.Files.Root, file), "");

        await PrepareAsync(host);

        Assert.Equal(2, sandbox.Commands.Count);
    }

    [Fact]
    public async Task Assert_a_changed_start_diff_checks_again()
    {
        MockSandbox sandbox = MockSandbox.EndingWith(exitCode: 0, output: "");
        SandboxBuildHost host = CreateHost(sandbox);
        await PrepareAsync(host);
        File.Delete(_repository.ReadTicket().StartDiff);

        await PrepareAsync(host);

        Assert.Equal(2, sandbox.Commands.Count);
    }

    [Fact]
    public async Task Assert_a_start_that_does_not_build_says_to_prepare_the_template()
    {
        MockSandbox sandbox = MockSandbox.EndingWith(exitCode: 1, output: "error NU1101: no xunit.v3");
        SandboxBuildHost host = CreateHost(sandbox);

        InvalidOperationException first =
            await Assert.ThrowsAsync<InvalidOperationException>(() => PrepareAsync(host));
        await Assert.ThrowsAsync<InvalidOperationException>(() => PrepareAsync(host));

        Assert.Contains(MockRepository.TicketName, first.Message, StringComparison.Ordinal);
        Assert.Contains(Template.HowToPrepare, first.Message, StringComparison.Ordinal);
        Assert.Contains("NU1101", first.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_sandbox_lost_before_a_start_is_built_does_not_blame_the_template()
    {
        SandboxBuildHost host = CreateHost(MockSandbox.Answering(new Sandbox.Lost("no sbx")));

        InvalidOperationException lost =
            await Assert.ThrowsAsync<InvalidOperationException>(() => PrepareAsync(host));

        Assert.Equal("no sbx", lost.Message);
    }

    private SandboxBuildHost CreateHost(MockSandbox sandbox) =>
        new SandboxBuildHost(_repository.Files, sandbox, MockTemplate.Usual);

    private static Dictionary<string, string> SelectWithoutFiles(IReadOnlyDictionary<string, string> environment) =>
        environment
            .Where(variable => variable.Key.StartsWith("GIT_CONFIG_", StringComparison.Ordinal))
            .Where(variable => variable.Key != "GIT_CONFIG_GLOBAL")
            .ToDictionary(StringComparer.Ordinal);

    private async Task<ShellWrapper> PrepareAsync(SandboxBuildHost host)
    {
        using TemporaryFolder workFolder = TemporaryFolder.Create("test-prepare");
        Ticket ticket = _repository.ReadTicket();
        Workspace workspace = Workspace.Create(_repository.Files, ticket, workFolder);
        return await host.PrepareRunAsync(ticket, workspace, Git.CreateBenchEnvironment(workFolder));
    }

    private ProcessRequest CreateRequest() =>
        new ProcessRequest(
            FileName: "dotnet",
            Arguments: ["test"],
            Environment: new Dictionary<string, string>(Git.CreateBenchEnvironment(_folder)) { ["SHELF"] = "oak" },
            Folder: _folder.Path,
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(1));
}
