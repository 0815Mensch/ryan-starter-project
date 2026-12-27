using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GraderFixture : IAsyncLifetime
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    public GraderFixture() => Ticket = _repository.ReadTicket();

    public RepositoryFiles Files => _repository.Files;

    public Ticket Ticket { get; }

    public async ValueTask InitializeAsync() => await MockProject.WriteAsync(Files, Ticket);

    public ValueTask DisposeAsync()
    {
        _repository.Dispose();
        return ValueTask.CompletedTask;
    }
}
