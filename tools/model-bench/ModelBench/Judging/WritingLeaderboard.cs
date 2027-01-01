using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static class WritingLeaderboard
{
    private const string RankHeader = "Rank";

    private const string ScoreHeader = "Score of counted runs";

    private const int TieTenths = 3;

    private const int TenthsPerPoint = 10;

    private const int ScoreColumn = 3;

    private static readonly string[] Headers =
        ["Setup", "Built", "Counted runs", "Highest tier passed", "Tokens per counted run", "Key"];

    public static string Write(IReadOnlyList<RunResult> current, IReadOnlyDictionary<RunResult, RunScore> scores)
    {
        ILookup<bool, Row> usesSkills = current
            .GroupBy(run => new RowKey(run.Setup, run.Place, run.Key.Shared))
            .Select(group => Climb(group.Key, [.. group]))
            .Select(row => row with { Means = PickMeans(row.Counted, scores) })
            .ToLookup(row => Setup.FromFolderName(row.Key.Setup).UsesSkills);
        string[] parts =
        [
            .. WritePart("## Writing leaderboard", Rank(usesSkills[true])),
            .. WritePart("## Writing without skills", ListByName(usesSkills[false])),
        ];
        return string.Join("\n\n", parts);
    }

    private static Row Climb(RowKey key, IReadOnlyList<RunResult> runs)
    {
        ILookup<int, RunResult> byTier =
            runs.Where(run => run.Repeat <= Ladder.RunsPerTicket).ToLookup(run => run.Tier);
        List<RunResult> reached = [];
        foreach (int tier in Enumerable.Range(1, Ladder.TopTier))
        {
            RunResult[] made = [.. byTier[tier]];
            reached.AddRange(made);
            bool isComplete = made.Length >= Ladder.RunsPerTier;
            if (!isComplete || !Ladder.IsTierPassed(made))
            {
                return new Row(key, reached, HighestTierPassed: tier - 1, IsFinished: isComplete);
            }
        }

        return new Row(key, reached, HighestTierPassed: Ladder.TopTier, IsFinished: true);
    }

    private static decimal[] PickMeans(IEnumerable<RunResult> runs, IReadOnlyDictionary<RunResult, RunScore> scores) =>
        [.. runs.Where(scores.ContainsKey).Select(run => scores[run].Change.Mean)];

    private static string[][] Rank(IEnumerable<Row> rows)
    {
        Row[] ordered =
        [
            .. rows
                .GroupBy(row => (row.IsRanked, row.Counted.Count))
                .OrderByDescending(group => group.Key)
                .SelectMany(group => group.Key.IsRanked ? SplitIntoTies(group) : [group])
                .SelectMany(OrderByTokens),
        ];
        return ordered.Length == 0
            ? []
            :
            [
                [RankHeader, .. InsertScore(Headers, ScoreHeader)],
                .. ordered.Select((row, index) => (string[])
                [
                    row.IsRanked ? RunFigures.Format(index + 1) : RunFigures.NoValue,
                    .. InsertScore(FormatCells(row), FormatScore(row)),
                ]),
            ];
    }

    private static IEnumerable<IEnumerable<Row>> SplitIntoTies(IEnumerable<Row> rows)
    {
        Row[] left = [.. rows.OrderByDescending(row => row.Means.Sum())];
        while (left.Length > 0)
        {
            decimal best = left[0].Means.Sum();
            Row[] tied =
            [
                .. left.TakeWhile(row =>
                    JudgedScore.RoundSum(TenthsPerPoint * (best - row.Means.Sum())) <= TieTenths * row.Counted.Count),
            ];
            yield return tied;
            left = left[tied.Length..];
        }
    }

    private static IEnumerable<Row> OrderByTokens(IEnumerable<Row> rows) =>
        rows
            .OrderBy(row => row.Tokens)
            .ThenBy(row => row.Key.Setup, StringComparer.Ordinal)
            .ThenBy(row => row.Key.Place)
            .ThenBy(row => row.Key.Shared, StringComparer.Ordinal);

    private static string[] InsertScore(string[] cells, string score) =>
        [.. cells[..ScoreColumn], score, .. cells[ScoreColumn..]];

    private static string FormatScore(Row row)
    {
        if (row.Counted.Count == 0)
        {
            return RunFigures.NoValue;
        }

        return row.Means.Length == row.Counted.Count
            ? Report.FormatAverage(row.Means)
            : $"{RunFigures.NoValue} ({RunFigures.Format(row.Means.Length)} of " +
                $"{RunFigures.Format(row.Counted.Count)} scored)";
    }

    private static string[][] ListByName(IEnumerable<Row> rows)
    {
        string[][] lines =
        [
            .. rows
                .OrderBy(row => row.Key.Setup, StringComparer.Ordinal)
                .ThenBy(row => row.Key.Place)
                .ThenBy(row => row.Key.Shared, StringComparer.Ordinal)
                .Select(FormatCells),
        ];
        return lines.Length == 0 ? [] : [Headers, .. lines];
    }

    private static string[] WritePart(string heading, string[][] table) =>
        table.Length == 0 ? [] : [heading, RunFigures.FormatTable(table[0], table[1..])];

    private static string[] FormatCells(Row row) =>
    [
        row.Key.Setup,
        Report.Name(row.Key.Place),
        $"{RunFigures.Format(row.Counted.Count)} of {RunFigures.Format(row.Runs.Count)}",
        RunFigures.Format(row.HighestTierPassed),
        row.Counted.Count == 0 ? RunFigures.NoValue : RunFigures.FormatTokens(row.Tokens / row.Counted.Count),
        Report.ShortKey(row.Key.Shared),
    ];

    private sealed record RowKey(string Setup, BuildPlace Place, string Shared);

    private sealed record Row(RowKey Key, IReadOnlyList<RunResult> Runs, int HighestTierPassed, bool IsFinished)
    {
        public decimal[] Means { get; init; } = [];

        public IReadOnlyList<RunResult> Counted => [.. Runs.Where(WrapperRuns.Counts)];

        public bool IsRanked => IsFinished && Means.Length == Counted.Count;

        public long Tokens
        {
            get
            {
                TokenCount sum = RunFigures.SumTokens(Counted);
                return sum.Input + sum.Output + sum.CacheWrite + sum.CacheRead;
            }
        }
    }
}
