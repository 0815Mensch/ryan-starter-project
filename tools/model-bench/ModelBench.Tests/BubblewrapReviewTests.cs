using ModelBench.Bubblewrap;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class BubblewrapReviewTests : IAsyncLifetime
{
    private const string UserInside = "1000";

    private readonly BubblewrapFixture _fixture = new BubblewrapFixture();

    private readonly MockRepository _repository = MockRepository.Create("\n");

    public async ValueTask InitializeAsync() => await BubblewrapOrSkip.StartAsync();

    public ValueTask DisposeAsync()
    {
        _fixture.Dispose();
        _repository.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Assert_a_reviewers_shell_command_runs_in_bubblewrap_on_its_own_copy()
    {
        MockWriterPrompt.Write(_repository.Files);
        TestFile.Write(Path.Combine(_repository.Files.BenchFolder, "review.md"), MockReviewedRun.ReviewText);
        string everyCopy = Path.Combine(Path.GetTempPath(), "modelbench", "*", "copy");
        List<SessionRequest> requests = [];
        MockShellSession sessions =
            new MockShellSession(requests.Add, [$"id -u; pwd; ls -d {everyCopy}"], _fixture.UserVariables);

        await RunAsync(sessions);

        Assert.Equal([Role.Writer, Role.Reviewer], requests.Select(request => request.Role));
        Assert.NotEqual(requests[0].Folder, requests[1].Folder);
        string copyOfReviewer = requests[1].Folder;
        Assert.Equal(
            $"{UserInside}\n{copyOfReviewer}\n{copyOfReviewer}\n",
            sessions.CommandOutcomes[1].Output);
    }

    private Task<TicketRunOutcome> RunAsync(MockShellSession sessions)
    {
        BubblewrapCommand command = new BubblewrapCommand(_fixture.PackageFolder);
        MockBuildHost host = new MockBuildHost(request => MockBuildHost.Passing.RunAsync(request.Folder, request))
        {
            CreateWrapper = workspace =>
                new ShellWrapper(command.ListWords(workspace.Root, workspace.GitEnvironment)),
        };
        TicketRun run = new TicketRun(
            _repository.Files,
            sessions,
            MockSessions.ResolveModelAsync,
            new RunOptions(
                new ResultStore(Path.Combine(_repository.Files.Root, ResultStore.FolderName)),
                MockReviewedRun.UsualLimits,
                host));
        return run.RunAsync(_repository.ReadTicket(), Setup.Parse("haiku/sonnet"), repeat: 1);
    }
}
