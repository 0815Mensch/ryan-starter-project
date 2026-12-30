using ModelBench.Local;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Judging;

internal static class LocalRunNotes
{
    private const string NotSent = "not sent";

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
}
