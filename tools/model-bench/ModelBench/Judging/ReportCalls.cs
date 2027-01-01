using ModelBench.Authoring;
using ModelBench.Running;

namespace ModelBench.Judging;

internal static class ReportCalls
{
    private const string RefusedHeading = "## Calls outside the folder, refused or without a result";

    private const string HolesHeading =
        "## Holes in the guard, to fix\n\nThese calls got through. Their runs are not counted. "
        + "Once a hole is fixed, delete its folder below `guard-holes`.";

    public static string[] Refused(ReportInputs inputs, IEnumerable<RunResult> current)
    {
        IEnumerable<RunCalls> runs = current.Select(run => new RunCalls(ResultStore.Name(run), run.Flags));
        IEnumerable<RunCalls> references = inputs.ReferenceRuns
            .Where(inputs.IsCurrent)
            .Select(run => new RunCalls($"{Reference.StoreFolder}/{ResultStore.Name(run)}", run.Flags));
        IEnumerable<RunCalls> reviews = inputs.Reviews
            .Where(review => inputs.CurrentCaseKeys.TryFind(review, out _))
            .Select(review => new RunCalls(ReviewStore.Name(review), review.Flags));
        IEnumerable<RunCalls> all = runs
            .Concat(references)
            .Concat(reviews)
            .Concat(ListSpecRuns(inputs, inputs.SpecRuns, folder: ""))
            .Concat(ListSpecRuns(inputs, inputs.ReferenceSpecRuns, folder: $"{ResultStore.ReferenceSpecsFolder}/"));
        return List(RefusedHeading, all.Where(run => run.Calls.Count > 0));
    }

    public static string[] Holes(IReadOnlyList<RunCalls> holes) => List(HolesHeading, holes);

    private static IEnumerable<RunCalls> ListSpecRuns(
        ReportInputs inputs,
        IReadOnlyList<SpecResult> runs,
        string folder) =>
        runs.Where(inputs.IsCurrent).Select(run => new RunCalls(folder + ResultStore.Name(run), run.Flags));

    private static string[] List(string heading, IEnumerable<RunCalls> runs)
    {
        string[] lines =
        [
            .. runs.Select(run => $"- {run.Run}: {string.Join(", ", run.Calls.Select(KeepOnOneLine))}"),
        ];
        return lines.Length == 0 ? [] : [heading, string.Join('\n', lines)];
    }

    private static string KeepOnOneLine(string call) =>
        string.Concat(call.Select(letter => char.IsControl(letter) ? ' ' : letter));
}
