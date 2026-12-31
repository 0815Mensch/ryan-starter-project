using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static class WritingLeaderboard
{
    private const int TopTier = 5;

    private const int RunsPerTicket = 3;

    private const int RunsPerTier = 9;

    private const int PassesNeeded = 8;

    private const string RankHeader = "Rank";

    private static readonly string[] Headers =
        ["Setup", "Built", "Counted runs", "Highest tier passed", "Tokens per counted run", "Key"];

    public static string Write(IReadOnlyList<RunResult> current)
    {
        ILookup<bool, Row> usesSkills = current
            .GroupBy(run => new RowKey(run.Setup, run.Place, run.Key.Shared))
            .Select(group => Climb(group.Key, [.. group]))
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
        ILookup<int, RunResult> byTier = runs.Where(run => run.Repeat <= RunsPerTicket).ToLookup(run => run.Tier);
        List<RunResult> reached = [];
        foreach (int tier in Enumerable.Range(1, TopTier))
        {
            RunResult[] made = [.. byTier[tier]];
            reached.AddRange(made);
            bool isComplete = made.Length >= RunsPerTier;
            if (!isComplete || made.Count(run => run.IsPassed) < PassesNeeded)
            {
                return new Row(key, reached, HighestTierPassed: tier - 1, IsFinished: isComplete);
            }
        }

        return new Row(key, reached, HighestTierPassed: TopTier, IsFinished: true);
    }

    private static string[][] Rank(IEnumerable<Row> rows)
    {
        Row[] ordered =
        [
            .. rows
                .OrderByDescending(row => row.IsFinished)
                .ThenByDescending(row => row.Counted.Count)
                .ThenBy(row => row.Tokens)
                .ThenBy(row => row.Key.Setup, StringComparer.Ordinal)
                .ThenBy(row => row.Key.Place)
                .ThenBy(row => row.Key.Shared, StringComparer.Ordinal),
        ];
        return ordered.Length == 0
            ? []
            :
            [
                [RankHeader, .. Headers],
                .. ordered.Select((row, index) => (string[])
                [
                    row.IsFinished ? RunFigures.Format(index + 1) : RunFigures.NoValue,
                    .. FormatCells(row),
                ]),
            ];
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
        table.Length == 0
            ? []
            : [heading, RunFigures.FormatTable([table[0], [.. table[0].Select(_ => "---")], .. table[1..]])];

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
        public IReadOnlyList<RunResult> Counted => [.. Runs.Where(WrapperRuns.Counts)];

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
