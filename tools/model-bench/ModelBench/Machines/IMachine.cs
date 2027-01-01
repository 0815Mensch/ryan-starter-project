namespace ModelBench.Machines;

public interface IMachine
{
    Task<MachineFacts> ReadFactsAsync();

    Task<IReadOnlyList<string>> ReadOllamaSettingsAsync();
}
