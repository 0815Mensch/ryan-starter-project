using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

internal static class LocalRunNotes
{
    private const string NotSent = "not sent";

    private static readonly string[] LoadHeaders =
    [
        "Setup", "Role", "Model", "Context size", "Largest prompt", "On graphics card", "On processor",
    ];

    public static IEnumerable<string> ListLoads(string heading, IEnumerable<LoadedRun> runs)
    {
        UsedLoad[] used = [.. runs.SelectMany(run => run.Loads.Select(load => new UsedLoad(run, load)))];
        if (used.Length == 0)
        {
            return [];
        }

        IEnumerable<string[]> lines = used
            .GroupBy(one => (one.Run.Setup, one.Load.Role, one.Load.Model))
            .OrderBy(group => group.Key)
            .Select(group => FormatLoads(group.Key, [.. group.Select(one => one.Load)]));
        return
        [
            heading,
            FormatTable(LoadHeaders, lines),
            SayRefused(used),
        ];
    }

    public static IEnumerable<string> SayDifferingOllamaVersions(IReadOnlyList<WrapperRuns> wrappers)
    {
        string[] versions =
        [
            .. wrappers
                .SelectMany(runs => runs.Runs)
                .SelectMany(run => run.OllamaVersions)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
        return versions.Length > 1
            ? [$"Different versions of Ollama were counted together: {string.Join(", ", versions)}."]
            : [];
    }

    public static IEnumerable<string> ListFirstRequests(IReadOnlyList<WrapperRuns> wrappers) =>
    [
        "## First requests",
        string.Join('\n', wrappers.OrderBy(runs => runs.Wrapper).SelectMany(ListOfWrapper)),
    ];

    private static string[] FormatLoads((string Setup, Role Role, string Model) key, LocalLoad[] loads)
    {
        long largest = loads.Max(load => load.LargestPromptTokens);
        return
        [
            key.Setup,
            key.Role.ToString().ToLowerInvariant(),
            key.Model,
            JoinDistinct(loads.Select(load => FormatTokens(load.ContextSize))),
            largest > 0 ? FormatTokens(largest) : NoValue,
            JoinDistinct(loads.Select(load => FormatPercent(load.Share, percent => percent))),
            JoinDistinct(loads.Select(load => FormatPercent(load.Share, percent => 100 - percent))),
        ];
    }

    private static string FormatPercent(ModelShare? share, Func<long, long> pickPart) =>
        share is null ? NoValue : $"{pickPart(share.GraphicsBytes * 100 / share.Bytes)}%";

    private static string JoinDistinct(IEnumerable<string> values) =>
        Join(values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    private static string SayRefused(UsedLoad[] used)
    {
        string[] lines =
        [
            .. used
                .Where(one => one.Load.IsPromptRefused)
                .Select(one => $"- {one.Run.Named}")
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
        return lines.Length == 0
            ? "No prompt was refused as too long."
            : $"Runs with a prompt refused as too long:\n{string.Join('\n', lines)}";
    }

    private static IEnumerable<string> ListOfWrapper(WrapperRuns runs)
    {
        string[] combinations =
        [
            .. runs.Runs
                .Select(run => run.FirstRequest)
                .OfType<FirstRequest>()
                .Select(Describe)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
        return (combinations.Length == 0 ? ["none recorded"] : combinations)
            .Select(combination => $"- {WrapperNames.NameOf(runs.Wrapper)}: {combination}");
    }

    private static string Describe(FirstRequest request)
    {
        string tools = string.Join(", ", request.Tools.Order(StringComparer.Ordinal));
        Sampling sampling = request.Sampling;
        return $"{request.Api} API; tools {(tools.Length == 0 ? "none" : tools)}; "
            + $"temperature {Show(sampling.Temperature)}, top_p {Show(sampling.TopP)}, top_k {Show(sampling.TopK)}";
    }

    private static string Show(string value) => value.Length == 0 ? NotSent : value;

    private sealed record UsedLoad(LoadedRun Run, LocalLoad Load);
}

internal sealed record LoadedRun(string Setup, string Named, IReadOnlyList<LocalLoad> Loads)
{
    public static LoadedRun Of(RunResult run) =>
        new LoadedRun(run.Setup, $"{run.Setup}, {run.Ticket}, run {Format(run.Repeat)}", run.LocalLoads);

    public static LoadedRun Of(SpecResult run) =>
        new LoadedRun(run.Setup, $"{run.Setup}, {run.Ticket}, run {Format(run.Repeat)}", run.LocalLoads);

    public static LoadedRun Of(ReviewResult review) => new LoadedRun(
        review.Setup,
        $"{review.Setup}, {review.Ticket}, {review.Case}, run {Format(review.Repeat)}",
        review.LocalLoads);
}
