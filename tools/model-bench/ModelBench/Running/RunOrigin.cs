using ModelBench.Machines;

namespace ModelBench.Running;

// When and on what a result was made. A setup without a local model has no Ollama settings.
public sealed record RunOrigin(
    DateTimeOffset StartedAt,
    MachineFacts Machine,
    IReadOnlyList<string>? OllamaSettings,
    IReadOnlyList<LocalModelFacts> LocalModels);
