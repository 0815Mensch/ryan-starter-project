using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GraderStopTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    private static readonly TimeSpan HangLimit = TimeSpan.FromSeconds(20);

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-graded");

    public void Dispose() => _work.Dispose();

    [Fact]
    public async Task Assert_a_hanging_test_ends_as_timed_out()
    {
        Workspace model = repository.CreateCopy(_work);
        string hanging = MockProject.MendedFee.Replace(
            "CountNotes() => 1;",
            "CountNotes() { while (true) { System.Threading.Thread.Sleep(100); } }",
            StringComparison.Ordinal);
        GraderFixture.Write(model, MockRepository.CodeFile, hanging);

        Grade grade = await repository.GradeAsync(model, MockBuildHost.BuildingHiddenTests, HangLimit);

        Assert.Equal(FailReason.BuildTimeLimit, grade.FailReason);
        Assert.Contains("Hidden tests: stopped at its time limit", grade.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_program_that_does_not_start_stops_the_runner()
    {
        MockBuildHost host = MockBuildHost.Answering(new Ran(new NotStarted("no such program")));

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.GradeAsync(repository.CreateCopy(_work), host));

        Assert.Contains("no such program", stop.Message, StringComparison.Ordinal);
    }
}
