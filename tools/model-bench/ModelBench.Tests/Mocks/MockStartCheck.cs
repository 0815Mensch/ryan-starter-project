using ModelBench.Running;

namespace ModelBench.Tests.Mocks;

internal sealed class MockStartCheck : IStartCheck
{
    private readonly List<StartCheckRequest> _requests = [];

    public IReadOnlyList<StartCheckRequest> Requests => _requests;

    public string Failure { get; init; } = "";

    public Task ThrowIfStartFailsAsync(StartCheckRequest request)
    {
        _requests.Add(request);
        return Failure.Length == 0
            ? Task.CompletedTask
            : Task.FromException(new InvalidOperationException(Failure));
    }
}
