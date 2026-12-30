using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public abstract record StageArguments(IReadOnlyList<string> CommandArguments, IReadOnlyList<Setup> Setups)
{
    private const string WrappersOption = "--wrappers";

    private const string ModelsOption = "--models";

    private static readonly string[] AllowedOptions = [WrappersOption, ModelsOption, .. SharedOptions.All];

    public static StageArguments Read(IReadOnlyList<string> arguments) =>
        arguments.Contains(WrappersOption) || arguments.Contains(ModelsOption)
            ? ReadStage(arguments)
            : new NoStage(arguments);

    private static NamedStage ReadStage(IReadOnlyList<string> arguments)
    {
        ILookup<string, string> options = ReadOptions(arguments);
        ModelChoice[] models = [.. SplitList(options[ModelsOption]).Select(ReadModel).Distinct()];
        Wrapper[] wrappers = [.. SplitList(options[WrappersOption]).Select(WrapperNames.Parse).Distinct()];
        if (models.Length == 0)
        {
            throw new FormatException($"Name them with {ModelsOption}: no local model is picked by default.");
        }

        if (wrappers.Length == 0)
        {
            throw new FormatException($"{ModelsOption} needs {WrappersOption}.");
        }

        IEnumerable<string> passedOn = options
            .Where(option => option.Key is not (WrappersOption or ModelsOption))
            .SelectMany(option => option.SelectMany(value => new[] { option.Key, value }));
        return new NamedStage(new StageCall(wrappers, models), [.. passedOn]);
    }

    private static ILookup<string, string> ReadOptions(IReadOnlyList<string> arguments)
    {
        List<KeyValuePair<string, string>> options = [];
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? name))
        {
            if (!AllowedOptions.Contains(name))
            {
                throw new FormatException(
                    $"{WrappersOption} and {ModelsOption} take no {name}: the first stage fixes its setups, "
                    + "tickets and repeats.");
            }

            options.Add(left.TryDequeue(out string? value)
                ? KeyValuePair.Create(name, value)
                : throw new FormatException($"{name} needs a value."));
        }

        return options.ToLookup(option => option.Key, option => option.Value, StringComparer.Ordinal);
    }

    private static IEnumerable<string> SplitList(IEnumerable<string> values) =>
        values.SelectMany(value => value.Split(','));

    private static ModelChoice ReadModel(string text)
    {
        ModelChoice model = ModelChoice.Parse(text);
        if (!model.IsLocal)
        {
            throw new FormatException($"A Claude model is refused in the first stage: {text}");
        }

        return model.Level == ModelChoice.ThinkingOff
            ? model
            : throw new FormatException($"Thinking is off in the first stage: {text}");
    }
}

public sealed record NoStage(IReadOnlyList<string> CommandArguments) : StageArguments(CommandArguments, []);

public sealed record NamedStage(StageCall Call, IReadOnlyList<string> CommandArguments)
    : StageArguments(CommandArguments, [.. Call.ListSetups()]);

public static class SharedOptions
{
    public const string MaxTurns = "--max-turns";

    public const string SessionMinutes = "--session-minutes";

    public const string BuildMinutes = "--build-minutes";

    public const string Builds = "--builds";

    public const string Results = "--results";

    public static readonly IReadOnlyList<string> All = [MaxTurns, SessionMinutes, BuildMinutes, Builds, Results];
}
