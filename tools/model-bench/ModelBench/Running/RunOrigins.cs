using ModelBench.Machines;
using ModelBench.Sessions;

namespace ModelBench.Running;

// The machine and the server's settings are read once; the models at each run, as one may be pulled again.
public sealed class RunOrigins(IMachine machine, IModelCatalog catalog, TimeProvider time)
{
    private Task<MachineFacts>? _facts;

    private Task<IReadOnlyList<string>>? _settings;

    public static RunOrigins Unread() =>
        new RunOrigins(new UnknownMachine(), new UnknownCatalog(), TimeProvider.System);

    public async Task<RunOrigin> StartAsync(Setup setup)
    {
        DateTimeOffset startedAt = time.GetUtcNow();
        _facts ??= machine.ReadFactsAsync();
        MachineFacts facts = await _facts;
        if (!setup.HasLocalRole)
        {
            return new RunOrigin(startedAt, facts, OllamaSettings: null, LocalModels: []);
        }

        _settings ??= machine.ReadOllamaSettingsAsync();
        IReadOnlyList<LocalModelFacts> models = await catalog.ReadAsync(ListLocalModels(setup));
        return new RunOrigin(startedAt, facts, await _settings, models);
    }

    private static IReadOnlyList<string> ListLocalModels(Setup setup)
    {
        IEnumerable<ModelChoice> models = setup.Reviewer is WithReviewer reviewer
            ? [setup.Writer, reviewer.Model]
            : [setup.Writer];
        return [.. models.Where(model => model.IsLocal).Select(model => model.Name).Distinct(StringComparer.Ordinal)];
    }
}
