using ModelBench.Machines;

namespace ModelBench.Running;

public sealed record RunOrigin(
    DateTimeOffset StartedAt,
    MachineFacts Machine,
    IReadOnlyList<string>? OllamaSettings,
    IReadOnlyList<LocalModelFacts> LocalModels);
