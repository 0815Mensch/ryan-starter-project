using ModelBench.Machines;

namespace ModelBench.Tests.Mocks;

internal sealed class MockMachine : IMachine
{
    public const string Setting = "OLLAMA_KV_CACHE_TYPE=q8_0";

    public static MachineFacts Facts { get; } = new MachineFacts(
        "Test OS 1.0", "Test CPU", "1024", [new GraphicsCard("Test GPU", "2048", "1.2.3")]);

    public int FactReads { get; private set; }

    public int SettingReads { get; private set; }

    // Answers with the first entry whose key the program's name and arguments hold.
    public static ReadProgram Programs(Dictionary<string, string> answers) => (fileName, arguments) =>
    {
        string call = $"{fileName} {string.Join(' ', arguments)}";
        KeyValuePair<string, string> answer =
            answers.FirstOrDefault(entry => call.Contains(entry.Key, StringComparison.Ordinal));
        return Task.FromResult(answer.Value ?? "");
    };

    public Task<MachineFacts> ReadFactsAsync()
    {
        FactReads++;
        return Task.FromResult(Facts);
    }

    public Task<IReadOnlyList<string>> ReadOllamaSettingsAsync()
    {
        SettingReads++;
        return Task.FromResult<IReadOnlyList<string>>([Setting]);
    }
}

internal sealed class MockCatalog : IModelCatalog
{
    public const string Quantization = "MXFP4";

    public Task<IReadOnlyList<LocalModelFacts>> ReadAsync(IReadOnlyList<string> names) =>
        Task.FromResult<IReadOnlyList<LocalModelFacts>>(
            [.. names.Select(name => new LocalModelFacts(name, MockModelServer.Digest, Quantization))]);
}
