using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;
using static ModelBench.Judging.Report;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

public static class SpecLeaderboard
{
    private const string Heading = "### Spec leaderboard";

    private const string ReferenceMark = "(reference)";

    private const string ReferenceLine =
        $"{ReferenceMark}: a reference contestant. Fable writes its specs and also judges them, "
        + "which likely favours it.";

    private const string FableName = "fable";

    private const string FableIdStart = "claude-fable-";

    private static readonly string[] Headers =
        ["Rank", "Setup", "Built", "Mean score", "Tokens per run", "Runs", "Specs not scored", "Key"];

    public static string Write(IEnumerable<SpecResult> current, ReportInputs inputs)
    {
        Dictionary<SpecResult, SpecRunScore> scores = inputs.SpecScores.ToDictionary(score => score.Run);
        int runsPerSetup = inputs.TicketCount * Ladder.RunsPerTicket;
        Row[] rows =
        [
            .. current
                .Where(run => run.Repeat <= Ladder.RunsPerTicket)
                .GroupBy(run => new RowKey(run.Setup, run.Place, run.Key.Shared))
                .Select(group => SumRow(group.Key, [.. group], scores, runsPerSetup))
                .OrderBy(row => row.Key.Setup, StringComparer.Ordinal)
                .ThenBy(row => row.Key.Place)
                .ThenBy(row => row.Key.Shared, StringComparer.Ordinal),
        ];
        string[] referenceLines = Array.Exists(rows, row => row.IsReference) ? [ReferenceLine] : [];
        return rows.Length == 0
            ? ""
            : string.Join(
                "\n\n",
                [Heading, FormatTable(Headers, Rank(rows)), .. referenceLines, SayApprovedMean(inputs)]);
    }

    private static Row SumRow(
        RowKey key,
        SpecResult[] runs,
        Dictionary<SpecResult, SpecRunScore> scores,
        int runsPerSetup) =>
        new Row(
            key,
            Runs: runs.Length,
            RunsDue: runsPerSetup,
            NotScored: runs.Count(run => run.Reason == FailReason.None && !scores.ContainsKey(run)),
            Points: JudgedScore.RoundSum(runs
                .Where(run => run.HasFinishedSpecReview && scores.ContainsKey(run))
                .Sum(run => scores[run].Spec.Mean)),
            Tokens: runs.SelectMany(run => run.Usage).Sum(usage => usage.Tokens.CountAll()));

    private static string[][] Rank(IReadOnlyList<Row> byName)
    {
        ILookup<bool, Row> isRanked = byName.ToLookup(row => row.IsRanked);
        return
        [
            .. isRanked[true]
                .OrderByDescending(row => row.Points)
                .ThenBy(row => row.Tokens)
                .Select((row, index) => FormatCells(row, rank: Format(index + 1), meanScore: row.FormatMeanScore())),
            .. isRanked[false].Select(row => FormatCells(row, rank: NoValue, meanScore: NoValue)),
        ];
    }

    private static string[] FormatCells(Row row, string rank, string meanScore) =>
    [
        rank,
        row.NameSetup(),
        Name(row.Key.Place),
        meanScore,
        FormatTokens(row.Tokens / row.Runs),
        $"{Format(row.Runs)} of {Format(row.RunsDue)}",
        Format(row.NotScored),
        ShortKey(row.Key.Shared),
    ];

    private static string SayApprovedMean(ReportInputs inputs) =>
        $"Approved specs: mean score {FormatAverage(inputs.ApprovedSpecScores.Select(score => score.Score.Mean))} "
        + $"({Format(inputs.ApprovedSpecScores.Count)} of {Format(inputs.TicketCount)} scored)";

    private sealed record RowKey(string Setup, BuildPlace Place, string Shared);

    private sealed record Row(RowKey Key, int Runs, int RunsDue, int NotScored, decimal Points, long Tokens)
    {
        public bool IsRanked => Runs == RunsDue && NotScored == 0;

        public bool IsReference
        {
            get
            {
                string writer = Setup.FromFolderName(Key.Setup).Writer.Name;
                return writer == FableName || writer.StartsWith(FableIdStart, StringComparison.Ordinal);
            }
        }

        public string NameSetup() => IsReference ? $"{Key.Setup} {ReferenceMark}" : Key.Setup;

        public string FormatMeanScore() =>
            (Points / RunsDue).ToString("0.00", CultureInfo.InvariantCulture);
    }
}
