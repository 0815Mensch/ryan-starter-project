using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Judging;

internal static class RunFigures
{
    public const string NoValue = "-";

    private const string NoneNamed = "none";

    private const string WholeTokens = "N0";

    public static string ListFailures(IReadOnlyList<RunResult> runs) =>
        ListFailures(runs.Select(run => run.Reason));

    public static string ListFailures(IEnumerable<FailReason> reasons) =>
        Join(reasons
            .Where(reason => reason != FailReason.None)
            .GroupBy(reason => reason)
            .OrderBy(group => group.Key)
            .Select(group => $"{group.Key} {Format(group.Count())}"));

    public static string FormatMeanMinutes(IReadOnlyList<RunResult> runs) =>
        FormatMeanMinutes(runs.Select(run => run.WallTime));

    public static string FormatMeanMinutes(IEnumerable<TimeSpan> times) =>
        TimeSpan.FromTicks((long)times.Average(time => time.Ticks))
            .TotalMinutes.ToString("0.0", CultureInfo.InvariantCulture);

    public static string CountTurns(IReadOnlyList<RunResult> runs) => Format(runs.Sum(run => run.ServerRequests));

    public static TokenCount SumTokens(IReadOnlyList<RunResult> runs) =>
        runs
            .SelectMany(run => run.Usage)
            .Aggregate(TokenCount.Zero, (total, usage) => total.Add(usage.Tokens));

    public static string ListReviews(IReadOnlyList<RunResult> runs) => Join(ReviewCounts.ListPerRun(runs));

    public static string ListVersions(IReadOnlyList<RunResult> runs) => Join(ListDistinctVersions(runs));

    public static IEnumerable<string> SayDifferingVersions(IReadOnlyList<WrapperRuns> wrappers) =>
        wrappers
            .OrderBy(runs => runs.Wrapper)
            .Select(runs => (runs.Wrapper, Versions: ListDistinctVersions(runs.Runs)))
            .Where(used => used.Versions.Length > 1)
            .Select(used => $"Different versions of {WrapperNames.NameOf(used.Wrapper)} were counted together: "
                + $"{Join(used.Versions)}.");

    public static string FormatTable(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        string[] separator = [.. headers.Select(_ => "---")];
        IReadOnlyList<string>[] table = [headers, separator, .. rows];
        return string.Join('\n', table.Select(cells => $"| {string.Join(" | ", cells)} |"));
    }

    public static string Join(IEnumerable<string> names)
    {
        string joined = string.Join(", ", names);
        return joined.Length == 0 ? NoneNamed : joined;
    }

    public static string Format(int number) => number.ToString(CultureInfo.InvariantCulture);

    public static string FormatTokens(long tokens) => tokens.ToString(WholeTokens, CultureInfo.InvariantCulture);

    private static string[] ListDistinctVersions(IReadOnlyList<RunResult> runs) =>
    [
        .. runs
            .SelectMany(run => run.Versions)
            .Select(version => version.Version)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];
}
