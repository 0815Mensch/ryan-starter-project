namespace ModelBench.Machines;

public interface IModelCatalog
{
    Task<IReadOnlyList<LocalModelFacts>> ReadAsync(IReadOnlyList<string> names);
}

public sealed record LocalModelFacts(string Name, string Digest, string Quantization)
{
    public static LocalModelFacts UnknownOf(string name) =>
        new LocalModelFacts(name, MachineFacts.UnknownText, MachineFacts.UnknownText);
}

public sealed class UnknownCatalog : IModelCatalog
{
    public Task<IReadOnlyList<LocalModelFacts>> ReadAsync(IReadOnlyList<string> names) =>
        Task.FromResult<IReadOnlyList<LocalModelFacts>>([.. names.Select(LocalModelFacts.UnknownOf)]);
}
