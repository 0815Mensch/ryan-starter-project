using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class BubblewrapRunTests(BubblewrapRun run) : IClassFixture<BubblewrapRun>, IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await BubblewrapOrSkip.StartAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Assert_a_run_builds_and_grades_in_bubblewrap()
    {
        ExitCode exitCode = await run.FinishOnceAsync();

        Assert.True(exitCode == ExitCode.Done, run.Output);
        Finished built = Assert.IsType<Finished>(run.CommandOutcomes[0]);
        Assert.True(built.ExitCode == 0, built.Output + built.Errors);
        Assert.Contains("runs-bwrap", run.RunFolder, StringComparison.Ordinal);
        Assert.True(ResultStore.TryRead(run.RunFolder, out RunResult? result));
        Assert.Equal(BuildPlace.Bubblewrap, result.Place);
        Assert.True(result.IsPassed, await run.ReadFileAsync("check.log"));
        Assert.Empty(result.Flags);
    }

    [Fact]
    public async Task Assert_a_shell_command_of_the_model_runs_closed()
    {
        ExitCode exitCode = await run.FinishOnceAsync();

        Assert.True(exitCode == ExitCode.Done, run.Output);
        string change = await run.ReadFileAsync("change.diff");
        Assert.Contains("+user 1000", change, StringComparison.Ordinal);
        Assert.Contains("+HOME=/home/bench", change, StringComparison.Ordinal);
        Assert.Contains("+repository closed", change, StringComparison.Ordinal);
        Assert.Contains("+devices lo", change, StringComparison.Ordinal);
        Assert.DoesNotContain(BubblewrapFixture.TokenOfTheUser, change, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_command_that_is_not_on_the_list_runs_closed()
    {
        ExitCode exitCode = await run.FinishOnceAsync();

        Assert.True(exitCode == ExitCode.Done, run.Output);
        Assert.Contains("+shell of 1000", await run.ReadFileAsync("change.diff"), StringComparison.Ordinal);
        Assert.Contains(run.EscapedFile, run.CommandOutcomes[1].Errors, StringComparison.Ordinal);
        Assert.False(File.Exists(run.EscapedFile));
    }

    [Fact]
    public async Task Assert_a_start_that_does_not_build_stops_before_the_session()
    {
        using BubblewrapRun broken = new BubblewrapRun();
        await broken.WriteProjectAsync();
        broken.BreakStart();

        ExitCode exitCode = await broken.CallAsync();

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Empty(broken.CommandOutcomes);
        Assert.False(ResultStore.TryRead(broken.RunFolder, out _));
        Assert.Contains("error CS", broken.Output, StringComparison.Ordinal);
        Assert.Contains(
            "dotnet restore tools/model-bench/project/Toolshed.slnx",
            broken.Output,
            StringComparison.Ordinal);
    }
}
