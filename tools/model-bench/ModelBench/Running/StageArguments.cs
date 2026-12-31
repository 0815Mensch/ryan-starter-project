using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public abstract record StageArguments(IReadOnlyList<string> CommandArguments)
{
    private const string ScreenOption = "--wrappers-skills";

    private const string FinalsOption = "--finals";

    private const string ModelsOption = "--models";

    private static readonly string[] StageOptions = [ScreenOption, FinalsOption];

    private static readonly string[] AllowedOptions = [.. StageOptions, ModelsOption, .. SharedOptions.All];

    public static StageArguments Read(IReadOnlyList<string> arguments) =>
        arguments.Any(argument => argument == ModelsOption || StageOptions.Contains(argument))
            ? ReadStage(arguments)
            : new NoStage(arguments);

    public abstract IEnumerable<Setup> ListSetups();

    private static StageArguments ReadStage(IReadOnlyList<string> arguments)
    {
        ILookup<string, string> options = ReadOptions(arguments);
        string[] stages = [.. StageOptions.Where(options.Contains)];
        if (stages.Length > 1)
        {
            throw new FormatException($"{string.Join(" and ", stages)}: one stage at a time.");
        }

        ModelChoice[] models = ReadModels(options);
        string stage = stages.Length == 1 ? stages[0] : "";
        Wrapper[] wrappers = [.. SplitList(options[stage]).Select(WrapperNames.Parse).Distinct()];
        if (wrappers.Length == 0)
        {
            throw new FormatException($"{ModelsOption} needs {ScreenOption} or {FinalsOption}.");
        }

        StageCall call = new StageCall(wrappers, models);
        return stage == FinalsOption
            ? new FinalsStage(call, PassOn(options))
            : new ScreenStage(call, PassOn(options));
    }

    private static ModelChoice[] ReadModels(ILookup<string, string> options)
    {
        ModelChoice[] models = [.. SplitList(options[ModelsOption]).Select(ReadModel).Distinct()];
        return models.Length > 0
            ? models
            : throw new FormatException($"Name them with {ModelsOption}: no local model is picked by default.");
    }

    private static string[] PassOn(ILookup<string, string> options) =>
    [
        .. options
            .Where(option => option.Key != ModelsOption && !StageOptions.Contains(option.Key))
            .SelectMany(option => option.SelectMany(value => new[] { option.Key, value })),
    ];

    private static ILookup<string, string> ReadOptions(IReadOnlyList<string> arguments)
    {
        List<KeyValuePair<string, string>> options = [];
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? name))
        {
            if (!AllowedOptions.Contains(name))
            {
                throw new FormatException(
                    $"{string.Join(", ", StageOptions)} and {ModelsOption} take no {name}: a stage fixes its "
                    + "setups, tickets and repeats.");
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
            throw new FormatException($"A Claude model is refused in a stage, which compares local ones: {text}");
        }

        return model.Level == ModelChoice.ThinkingOff
            ? model
            : throw new FormatException($"Thinking is off in both stages: {text}");
    }
}

public sealed record NoStage(IReadOnlyList<string> CommandArguments) : StageArguments(CommandArguments)
{
    public override IEnumerable<Setup> ListSetups() => [];
}

public sealed record ScreenStage(StageCall Call, IReadOnlyList<string> CommandArguments)
    : StageArguments(CommandArguments)
{
    public override IEnumerable<Setup> ListSetups() => Call.ListSetups();
}

public sealed record FinalsStage(StageCall Call, IReadOnlyList<string> CommandArguments)
    : StageArguments(CommandArguments)
{
    public override IEnumerable<Setup> ListSetups() => Call.ListSetups();
}

public static class SharedOptions
{
    public const string MaxTurns = "--max-turns";

    public const string SessionMinutes = "--session-minutes";

    public const string BuildMinutes = "--build-minutes";

    public const string Builds = "--builds";

    public const string Results = "--results";

    public static readonly IReadOnlyList<string> All = [MaxTurns, SessionMinutes, BuildMinutes, Builds, Results];
}
