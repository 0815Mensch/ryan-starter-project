using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GraderFixture : IAsyncLifetime
{
    public static readonly TimeSpan Generous = TimeSpan.FromMinutes(5);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    public GraderFixture() => Ticket = _repository.ReadTicket();

    public RepositoryFiles Files => _repository.Files;

    public Ticket Ticket { get; }

    public static TemporaryFolder CreateWorkFolder() => TemporaryFolder.Create("test-graded");

    public static void Write(Workspace model, string file, string text) =>
        TestFile.Write(Path.Combine(model.Root, file), text);

    public static void AssertPassed(Grade grade) => Assert.True(grade.FailReason == FailReason.None, grade.Log);

    public async ValueTask InitializeAsync() => await MockProject.WriteAsync(Files, Ticket);

    public ValueTask DisposeAsync()
    {
        _repository.Dispose();
        return ValueTask.CompletedTask;
    }

    public Workspace CreateCopy(TemporaryFolder work) => Workspace.Create(Files, Ticket, work);

    public Workspace CreateMendedCopy(TemporaryFolder work)
    {
        Workspace model = CreateCopy(work);
        Write(model, MockRepository.CodeFile, MockProject.MendedFee);
        return model;
    }

    public Task<Grade> GradeAsync(Workspace model, IBuildHost host) => GradeAsync(model, host, Generous);

    public Task<Grade> GradeAsync(Workspace model, IBuildHost host, TimeSpan buildLimit) =>
        new Grader(Files, host).GradeAsync(Ticket, model, buildLimit);

    public Task<CheckGrade> CheckAsync(Workspace model, IBuildHost host) =>
        new Grader(Files, host).CheckAsync(Ticket, model, Generous);
}
