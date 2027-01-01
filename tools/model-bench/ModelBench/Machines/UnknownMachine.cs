namespace ModelBench.Machines;

public sealed class UnknownMachine : IMachine
{
    public Task<MachineFacts> ReadFactsAsync() => Task.FromResult(MachineFacts.Unknown);

    public Task<IReadOnlyList<string>> ReadOllamaSettingsAsync() => Task.FromResult(OllamaSettings.Unknown);
}
