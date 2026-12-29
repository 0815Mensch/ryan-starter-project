using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class FirstStage(RepeatedRuns runs, RepositoryFiles files, string resultsFolder)
{
    public static readonly IReadOnlyList<string> TicketNames =
        ["1-1-due-day-fee", "1-2-search-capitals", "1-3-returned-tool", "3-3-loan-limit"];

    public async Task<StageReportResult> RunAsync(
        IReadOnlyList<Wrapper> wrappers,
        IReadOnlyList<ModelChoice> models)
    {
        StageCall call = new StageCall(wrappers, models);
        Ticket[] tickets = FindTickets();
        List<RunResult> results = [];
        Dictionary<StageRun, RunKey> currentKeys = [];
        foreach ((Setup setup, Ticket ticket) in call.ListSetups()
            .SelectMany(setup => tickets.Select(ticket => (setup, ticket))))
        {
            IReadOnlyList<RunResult> stored = await runs.RunAsync(ticket, setup, repeats: 1);
            if (stored.Count == 0)
            {
                break;
            }

            // A run is only handed back with the key it has now.
            results.Add(stored[0]);
            currentKeys[new StageRun(setup.FolderName, ticket.Name)] = stored[0].Key;
        }

        StageReportResult report = StageReport.Write(results, call, currentKeys);
        await new StageRecords(resultsFolder).SaveAsync(report);
        return report;
    }

    private Ticket[] FindTickets()
    {
        IReadOnlyList<Ticket> tickets = Ticket.ReadAll(files.BenchFolder);
        return
        [
            .. TicketNames.Select(name => tickets.FirstOrDefault(ticket => ticket.Name == name)
                ?? throw new InvalidOperationException($"The first stage needs the ticket {name}.")),
        ];
    }
}

public sealed record StageCall(IReadOnlyList<Wrapper> Wrappers, IReadOnlyList<ModelChoice> Models)
{
    public IReadOnlySet<Wrapper> WithoutSubagents { get; init; } = TwoBest.WithoutSubagents;

    public static Setup CreateSetup(ModelChoice model, Wrapper wrapper) =>
        new Setup(model, new NoReviewer(), UsesSkills: false) { Wrapper = new Named(wrapper) };

    public IEnumerable<Setup> ListSetups() =>
        Models.SelectMany(model => Wrappers.Select(wrapper => CreateSetup(model, wrapper)));
}

public abstract record StageArguments(IReadOnlyList<string> CommandArguments)
{
    private const string WrappersOption = "--wrappers";

    private const string ModelsOption = "--models";

    private static readonly string[] AllowedOptions =
    [
        WrappersOption,
        ModelsOption,
        "--max-turns",
        "--session-minutes",
        "--build-minutes",
        "--builds",
        "--results",
    ];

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

        StageCall call = new StageCall(wrappers, models);
        IEnumerable<string> setups = models.SelectMany(model =>
            wrappers.Select(wrapper => $"{model}~{WrapperNames.NameOf(wrapper)}"));
        IEnumerable<string> passedOn = options
            .Where(option => option.Key is not (WrappersOption or ModelsOption))
            .SelectMany(option => option.SelectMany(value => new[] { option.Key, value }));
        return new NamedStage(call, [.. setups, .. passedOn]);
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

public sealed record NoStage(IReadOnlyList<string> CommandArguments) : StageArguments(CommandArguments);

public sealed record NamedStage(StageCall Call, IReadOnlyList<string> CommandArguments)
    : StageArguments(CommandArguments);

public sealed class StageRecords(string resultsFolder)
{
    public const string WinnerFile = "winner.txt";

    public const string TwoBestFile = "two-best.txt";

    public Winners ReadWinners()
    {
        string file = Locate(WinnerFile);
        return File.Exists(file)
            ? Winners.NoneRecorded with { WithoutSkills = WrapperNames.Parse(File.ReadAllText(file).Trim()) }
            : Winners.NoneRecorded;
    }

    public Setup[] CompleteSetups(IReadOnlyList<Setup> setups, BuildPlace place)
    {
        Winners recorded = ReadWinners();
        Setup[] complete = [.. setups.Select(setup => setup.Resolve(recorded)).Distinct()];
        string? refusal = complete
            .SelectMany(setup => new[] { setup.RefuseUnbuilt(), setup.RefusePlace(place) })
            .FirstOrDefault(refusal => refusal.Length > 0);
        return refusal is null ? complete : throw new FormatException(refusal);
    }

    public async Task SaveAsync(StageReportResult report)
    {
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Locate(StageReport.FileName), report.Markdown);
        if (report.Winner is not Chosen winner)
        {
            return;
        }

        await File.WriteAllTextAsync(Locate(WinnerFile), ListLines(winner.Value));
        if (report.Best is Pair best)
        {
            await File.WriteAllTextAsync(Locate(TwoBestFile), ListLines(best.First, best.Second));
        }
        else
        {
            File.Delete(Locate(TwoBestFile));
        }
    }

    private static string ListLines(params Wrapper[] wrappers) =>
        string.Concat(wrappers.Select(wrapper => WrapperNames.NameOf(wrapper) + "\n"));

    private string Locate(string file) => Path.Combine(resultsFolder, file);
}
