using System.Diagnostics;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public abstract record StageArguments(IReadOnlyList<string> CommandArguments)
{
    private const string WrappersOption = "--wrappers";

    private const string SkillsStageFlag = "--wrappers-skills";

    private const string ModelsOption = "--models";

    private static readonly string[] AllowedOptions = [WrappersOption, ModelsOption, .. SharedOptions.All];

    public static StageArguments Read(IReadOnlyList<string> arguments)
    {
        if (arguments.Contains(SkillsStageFlag))
        {
            return ReadSkillsStage(arguments);
        }

        return arguments.Contains(WrappersOption) || arguments.Contains(ModelsOption)
            ? ReadStage(arguments)
            : new NoStage(arguments);
    }

    public abstract IEnumerable<Setup> ListSetups(StageRecords records);

    private static NamedStage ReadStage(IReadOnlyList<string> arguments)
    {
        ILookup<string, string> options = ReadOptions(arguments);
        ModelChoice[] models = ReadModels(options);
        Wrapper[] wrappers = [.. SplitList(options[WrappersOption]).Select(WrapperNames.Parse).Distinct()];
        if (wrappers.Length == 0)
        {
            throw new FormatException($"{ModelsOption} needs {WrappersOption} or {SkillsStageFlag}.");
        }

        return new NamedStage(new StageCall(wrappers, models), PassOn(options));
    }

    private static SkillsStage ReadSkillsStage(IReadOnlyList<string> arguments)
    {
        ILookup<string, string> options =
            ReadOptions([.. arguments.Where(argument => argument != SkillsStageFlag)]);
        return options.Contains(WrappersOption)
            ? throw new FormatException(
                $"{SkillsStageFlag} takes no {WrappersOption}: it runs the two recorded wrappers.")
            : new SkillsStage(ReadModels(options), PassOn(options));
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
            .Where(option => option.Key is not (WrappersOption or ModelsOption))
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
                    $"{WrappersOption}, {SkillsStageFlag} and {ModelsOption} take no {name}: a stage fixes its "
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
    public override IEnumerable<Setup> ListSetups(StageRecords records) => [];
}

public sealed record NamedStage(StageCall Call, IReadOnlyList<string> CommandArguments)
    : StageArguments(CommandArguments)
{
    public override IEnumerable<Setup> ListSetups(StageRecords records) => Call.ListSetups();
}

public sealed record SkillsStage(IReadOnlyList<ModelChoice> Models, IReadOnlyList<string> CommandArguments)
    : StageArguments(CommandArguments)
{
    public override IEnumerable<Setup> ListSetups(StageRecords records) => records.ReadTwoBest() switch
    {
        Pair best => StageCall.WithSkills(best, Models).ListSetups(),
        NoPair none => throw new FormatException(none.Why),
        _ => throw new UnreachableException(),
    };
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
