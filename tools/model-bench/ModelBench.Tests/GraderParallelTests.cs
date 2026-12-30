using System.Collections.Concurrent;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GraderParallelTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    private const string HiddenTestsProgram = "dotnet";

    private const string CheckProgram = "sh";

    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan TimeToEndTooEarly = TimeSpan.FromMilliseconds(300);

    private readonly TemporaryFolder _work = GraderFixture.CreateWorkFolder();

    private readonly TaskCompletionSource _firstIsLost = CreateSignal();

    private readonly TaskCompletionSource _otherMayEnd = CreateSignal();

    public void Dispose() => _work.Dispose();

    [Fact]
    public async Task Assert_the_hidden_tests_and_the_check_run_at_the_same_time_in_their_own_copies()
    {
        ConcurrentBag<string> folders = [];
        using Barrier bothRun = new Barrier(participantCount: 2);
        MockBuildHost host = new MockBuildHost(async command =>
        {
            await Task.Yield();
            folders.Add(command.Folder);
            Assert.True(bothRun.SignalAndWait(LongestWait), $"{command.FileName} ran alone.");
            return await MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        Grade grade = await repository.GradeAsync(repository.CreateMendedCopy(_work), host);

        GraderFixture.AssertPassed(grade);
        Assert.Equal(2, folders.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData(HiddenTestsProgram)]
    [InlineData(CheckProgram)]
    public async Task Assert_a_lost_build_is_reported_after_the_other_has_ended(string lostProgram)
    {
        MockBuildHost host = LosingFirst(lostProgram, other: new Ran(MockTicketBuilds.Passed));

        Task<Grade> grading = repository.GradeAsync(repository.CreateMendedCopy(_work), host);
        await _firstIsLost.Task.WaitAsync(LongestWait, TestContext.Current.CancellationToken);
        Task early = await Task.WhenAny(
            grading,
            Task.Delay(TimeToEndTooEarly, TestContext.Current.CancellationToken));
        Assert.NotSame(grading, early);
        _otherMayEnd.SetResult();

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(() => grading);
        Assert.Contains($"no sbx for {lostProgram}", stop.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_two_lost_builds_report_the_hidden_tests()
    {
        MockBuildHost host = LosingFirst(CheckProgram, other: new Lost("no sbx for the hidden tests"));

        Task<Grade> grading = repository.GradeAsync(repository.CreateMendedCopy(_work), host);
        await _firstIsLost.Task.WaitAsync(LongestWait, TestContext.Current.CancellationToken);
        _otherMayEnd.SetResult();

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(() => grading);
        Assert.Contains("no sbx for the hidden tests", stop.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_graded_build_is_handed_over_without_build_servers()
    {
        ConcurrentBag<ProcessRequest> commands = [];
        MockBuildHost host = new MockBuildHost(command =>
        {
            commands.Add(command);
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        await repository.GradeAsync(repository.CreateMendedCopy(_work), host);

        Assert.Equal(2, commands.Count);
        Assert.All(commands, command => Assert.Equal("false", command.Environment["UseSharedCompilation"]));
        Assert.All(commands, command => Assert.Equal("1", command.Environment["MSBUILDDISABLENODEREUSE"]));
    }

    private static TaskCompletionSource CreateSignal() =>
        new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    private MockBuildHost LosingFirst(string program, BuildRun other) => new MockBuildHost(async command =>
    {
        if (command.FileName == program)
        {
            _firstIsLost.SetResult();
            return new Lost($"no sbx for {program}");
        }

        await _otherMayEnd.Task;
        return other;
    });
}
