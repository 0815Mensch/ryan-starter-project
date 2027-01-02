using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static class WritingLeaderboard
{
    private const string RankHeader = "Rank";

    private const string ScoreHeader = "Score of counted runs";

    private const int ScoreColumn = 3;

    private static readonly string[] Headers =
        ["Setup", "Built", "Counted runs", "Highest tier passed", "Tokens per run", "Key"];

    public static string Write(IReadOnlyList<RunResult> current, IReadOnlyDictionary<RunResult, RunScore> scores)
    {
        ILookup<bool, Row> usesSkills = current
            .GroupBy(run => new RowKey(run.Setup, run.Place, run.Key.Shared))
            .Select(group => Climb(group.Key, [.. group]))
            .Select(row => Weigh(row, scores))
            .ToLookup(row => Setup.FromFolderName(row.Key.Setup).UsesSkills);
        string[] parts =
        [
            .. WritePart("## Writing leaderboard", Rank(usesSkills[true]), usesSkills[true]),
            .. WritePart("## Writing without skills", ListByName(usesSkills[false]), usesSkills[false]),
        ];
        return string.Join("\n\n", parts);
    }

    private static Row Climb(RowKey key, IReadOnlyList<RunResult> runs)
    {
        ILookup<int, RunResult> byTier = runs.ToLookup(run => run.Tier);
        List<RunResult> reached = [];
        foreach (int tier in Enumerable.Range(1, Ladder.TopTier))
        {
            RunResult[] made = [.. byTier[tier]];
            reached.AddRange(made);
            RunResult[] deciding = [.. made.Where(run => Ladder.IsDeciding(run.Repeat))];
            bool isComplete = deciding.Length >= Ladder.RunsPerTier;
            if (!isComplete || !Ladder.IsTierPassed(deciding))
            {
                return new Row(key, reached, HighestTierPassed: tier - 1, IsFinished: isComplete);
            }
        }

        return new Row(key, reached, HighestTierPassed: Ladder.TopTier, IsFinished: true);
    }

    private static Row Weigh(Row row, IReadOnlyDictionary<RunResult, RunScore> scores)
    {
        Func<RunResult, decimal> weigh = RepeatWeighing.WeighBy(row.Runs, run => run.Ticket);
        RunResult[] scored = [.. row.Counted.Where(scores.ContainsKey)];
        return row with
        {
            CountedWeight = JudgedScore.RoundSum(row.Counted.Sum(weigh)),
            ScoreSum = JudgedScore.RoundSum(scored.Sum(run => weigh(run) * scores[run].Change.Mean)),
            ScoredCount = scored.Length,
            TieTokens = row.Runs.Count == 0
                ? 0
                : JudgedScore.RoundSum(row.Runs.Sum(run => weigh(run) * CountTokens(run)) / row.Runs.Sum(weigh)),
        };
    }

    private static long CountTokens(RunResult run) => run.Usage.Sum(usage => usage.Tokens.CountAll());

    private static string[][] Rank(IEnumerable<Row> rows)
    {
        Row[] ordered =
        [
            .. rows
                .GroupBy(row => (row.IsRanked, row.CountedWeight))
                .OrderByDescending(group => group.Key)
                .SelectMany(group => group.Key.IsRanked
                    ? ScoreTies.Split(group, row => row.ScoreSum, group.Key.CountedWeight)
                    : [group])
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

    private static IEnumerable<Row> OrderByTokens(IEnumerable<Row> rows) =>
        rows
            .OrderBy(row => row.TieTokens)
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

        return row.ScoredCount == row.Counted.Count
            ? (row.ScoreSum / row.CountedWeight).ToString("0.00", CultureInfo.InvariantCulture)
            : $"{RunFigures.NoValue} ({RunFigures.Format(row.ScoredCount)} of " +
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

    private static string[] WritePart(string heading, string[][] table, IEnumerable<Row> rows)
    {
        if (table.Length == 0)
        {
            return [];
        }

        string[] part = [heading, RunFigures.FormatTable(table[0], table[1..])];
        bool hasFurther = RepeatWeighing.HasFurther(rows.SelectMany(row => row.Runs).Select(run => run.Repeat));
        return hasFurther ? [.. part, RepeatWeighing.Note("ticket as 3 runs")] : part;
    }

    private static string[] FormatCells(Row row) =>
    [
        row.Key.Setup,
        Report.Name(row.Key.Place),
        $"{RunFigures.Format(row.Counted.Count)} of {RunFigures.Format(row.Runs.Count)}",
        RunFigures.Format(row.HighestTierPassed),
        row.Runs.Count == 0 ? RunFigures.NoValue : RunFigures.FormatTokens(row.MeanTokens),
        Report.ShortKey(row.Key.Shared),
    ];

    private sealed record RowKey(string Setup, BuildPlace Place, string Shared);

    private sealed record Row(RowKey Key, IReadOnlyList<RunResult> Runs, int HighestTierPassed, bool IsFinished)
    {
        public decimal CountedWeight { get; init; }

        public decimal ScoreSum { get; init; }

        public int ScoredCount { get; init; }

        public decimal TieTokens { get; init; }

        public IReadOnlyList<RunResult> Counted => [.. Runs.Where(WrapperRuns.Counts)];

        public bool IsRanked => IsFinished && ScoredCount == Counted.Count;

        public long MeanTokens => Runs.Sum(CountTokens) / Runs.Count;
    }
}
