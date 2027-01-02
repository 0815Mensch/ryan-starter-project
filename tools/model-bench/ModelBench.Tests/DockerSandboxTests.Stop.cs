using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed partial class DockerSandboxTests
{
    [Fact]
    public async Task Assert_a_command_told_to_stop_ends_before_its_time_limit()
    {
        using CancellationTokenSource stop = new CancellationTokenSource();
        ProcessRequest command = CreateCommand("touch started; sleep 60", Generous) with { Stop = stop.Token };
        Task<SandboxRun> running = RunAsync(command);
        await Wait.PollAsync(() => File.Exists(Path.Combine(SharedFolder, "started")) || running.IsCompleted);
        await stop.CancelAsync();

        Ran ran = Assert.IsType<Ran>(await running);

        Assert.IsType<CutShort>(ran.Outcome);
    }
}
