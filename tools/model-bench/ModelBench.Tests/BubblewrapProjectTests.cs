using ModelBench.Bubblewrap;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Tests;

[Collection(BuildTests.Name)]
public sealed class BubblewrapProjectTests : IDisposable
{
    private readonly TemporaryFolder _ticketFolder = TemporaryFolder.Create("test-ticket");

    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-project");

    public void Dispose()
    {
        _ticketFolder.Dispose();
        _workFolder.Dispose();
    }

    [Theory]
    [InlineData("sh", ".githooks/check")]
    [InlineData("dotnet", "test")]
    public async Task Assert_the_projects_check_and_tests_pass_inside(string program, string argument)
    {
        await BubblewrapOrSkip.StartAsync();
        RepositoryFiles files = new RepositoryFiles(Fixture.Locate("../../../.."));
        Ticket unchanged = new Ticket(Name: "1-1-unchanged", Tier: 1, Folder: _ticketFolder.Path);
        Workspace workspace = Workspace.Create(files, unchanged, _workFolder);
        BubblewrapBuildHost host = new BubblewrapBuildHost(files, _ticketFolder.Path, UserEnvironment.Read());

        BuildRun run = await host.RunAsync(
            workspace.Root,
            new ProcessRequest(
                FileName: program,
                Arguments: [argument],
                Environment: Git.CreateBenchEnvironment(_workFolder),
                Folder: workspace.Root,
                Input: "",
                TimeLimit: GraderFixture.Generous));

        Finished finished = Assert.IsType<Finished>(Assert.IsType<Ran>(run).Outcome);
        Assert.True(finished.ExitCode == 0, finished.Output + finished.Errors);
    }
}
