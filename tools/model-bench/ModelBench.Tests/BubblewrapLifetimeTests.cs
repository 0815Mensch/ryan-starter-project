using System.Diagnostics;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class BubblewrapLifetimeTests : IAsyncLifetime
{
    private static readonly TimeSpan TimeToEnd = TimeSpan.FromSeconds(10);

    private const string QuietCommand = "echo tick > ticks.txt; sleep 3; echo done";

    private readonly BubblewrapFixture _fixture = new BubblewrapFixture();

    public async ValueTask InitializeAsync() => await BubblewrapOrSkip.StartAsync();

    public ValueTask DisposeAsync()
    {
        _fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Assert_a_program_left_in_the_background_ends_with_its_command()
    {
        await _fixture.ReadAsync(EveryTick + " & sleep 1");

        await AssertNothingTicksAsync();
    }

    [Fact]
    public async Task Assert_a_command_ends_at_its_time_limit()
    {
        BuildRun run = await _fixture.TryAsync("echo started; " + EveryTick, TimeSpan.FromSeconds(3));

        Assert.Equal("started\n", Assert.IsType<TimedOut>(Assert.IsType<Ran>(run).Outcome).Output);
        await AssertNothingTicksAsync();
    }

    [Fact]
    public async Task Assert_a_quiet_command_outlives_the_thread_that_asked_for_it()
    {
        ProcessOutcome outcome = await AskOnThreadThatEndsAsync(() => _fixture.StartAsync(QuietCommand));

        Assert.Equal(new Finished(ExitCode: 0, Output: "done\n", Errors: ""), outcome);
    }

    [Fact]
    public async Task Assert_a_command_in_the_shell_of_the_user_outlives_the_thread_that_asked_for_it()
    {
        ProcessOutcome outcome = await AskOnThreadThatEndsAsync(
            () => _fixture.RunInShellOfTheUserAsync(_fixture.Wrap(QuietCommand)));

        Assert.Equal(new Finished(ExitCode: 0, Output: "done\n", Errors: ""), outcome);
    }

    [Fact]
    public async Task Assert_the_sandbox_ends_with_the_program_that_started_it()
    {
        ProcessStartInfo start = new ProcessStartInfo("bash", ["-c", _fixture.Wrap(EveryTick) + "; true"])
        {
            WorkingDirectory = _fixture.Copy,
        };
        using Process shell = Process.Start(start) ?? throw new InvalidOperationException("bash did not start.");
        Assert.True(WaitForTick(), "The program never started.");

        shell.Kill(entireProcessTree: false);

        await AssertNothingTicksAsync();
    }

    private static string EveryTick => "while true; do echo tick >> ticks.txt; sleep 0.1; done";

    private string TickFile => Path.Combine(_fixture.Copy, "ticks.txt");

    private bool WaitForTick() => SpinWait.SpinUntil(HasTicked, TimeToEnd);

    private bool HasTicked() => new FileInfo(TickFile) is { Exists: true, Length: > 0 };

    private async Task<ProcessOutcome> AskOnThreadThatEndsAsync(Func<Task<ProcessOutcome>> ask)
    {
        Task<ProcessOutcome> running = Task.FromException<ProcessOutcome>(new InvalidOperationException("Not asked."));
        Thread asking = new Thread(() =>
        {
            running = ask();
            WaitForTick();
        });
        asking.Start();
        asking.Join();
        return await running;
    }

    private async Task AssertNothingTicksAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        long before = new FileInfo(TickFile).Length;
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

        Assert.NotEqual(0, before);
        Assert.Equal(before, new FileInfo(TickFile).Length);
    }
}
