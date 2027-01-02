using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;
using static ModelBench.Judging.Report;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

public static class SpecLeaderboard
{
    private const string Heading = "### Spec leaderboard";

    private static readonly string[] Headers =
        ["Rank", "Setup", "Built", "Mean score", "Tokens per run", "Runs", "Specs not scored", "Key"];

    public static string Write(IEnumerable<SpecResult> current, ReportInputs inputs)
    {
        Dictionary<SpecResult, SpecRunScore> scores = inputs.SpecScores.ToDictionary(score => score.Run);
        int runsPerSetup = inputs.TicketCount * Ladder.RunsPerTicket;
        Row[] rows =
        [
            .. current
                .GroupBy(run => new RowKey(run.Setup, run.Place, run.Key.Shared))
                .Select(group => SumRow(group.Key, [.. group], scores, runsPerSetup))
                .OrderBy(row => row.Key.Setup, StringComparer.Ordinal)
                .ThenBy(row => row.Key.Place)
                .ThenBy(row => row.Key.Shared, StringComparer.Ordinal),
        ];
        return rows.Length == 0
            ? ""
            : string.Join("\n\n", [Heading, .. WriteTable(rows, runsPerSetup), SayApprovedMean(inputs)]);
    }

    private static string[] WriteTable(Row[] rows, int runsPerSetup)
    {
        string table = FormatTable(Headers, Rank(rows, runsPerSetup));
        return Array.Exists(rows, row => row.Runs > row.Deciding)
            ? [table, RepeatWeighing.Note("ticket as 3 runs")]
            : [table];
    }

    private static Row SumRow(
        RowKey key,
        SpecResult[] runs,
        Dictionary<SpecResult, SpecRunScore> scores,
        int runsPerSetup)
    {
        Func<SpecResult, decimal> weigh = RepeatWeighing.WeighBy(runs, run => run.Ticket);
        return new Row(
            key,
            Runs: runs.Length,
            RunsDue: runsPerSetup,
            NotScored: runs.Count(run => NeedsScore(run) && !scores.ContainsKey(run)),
            Points: JudgedScore.RoundSum(runs
                .Where(run => run.HasFinishedSpecReview && scores.ContainsKey(run))
                .Sum(run => weigh(run) * scores[run].Spec.Mean)),
            Tokens: runs.Sum(CountTokens))
        {
            Deciding = runs.Count(run => Ladder.IsDeciding(run.Repeat)),
            TieTokens = JudgedScore.RoundSum(runs.Sum(run => weigh(run) * CountTokens(run))),
        };
    }

    private static long CountTokens(SpecResult run) => run.Usage.Sum(usage => usage.Tokens.CountAll());

    internal static bool NeedsScore(SpecResult run) => run.Reason == FailReason.None && run.HasFinishedSpecReview;

    private static string[][] Rank(IReadOnlyList<Row> byName, int runsPerSetup)
    {
        ILookup<bool, Row> isRanked = byName.ToLookup(row => row.IsRanked);
        return
        [
            .. ScoreTies.Split(isRanked[true], row => row.Points, runsPerSetup)
                .SelectMany(tied => tied
                    .OrderBy(row => row.TieTokens)
                    .ThenBy(row => row.Key.Setup, StringComparer.Ordinal)
                    .ThenBy(row => row.Key.Place)
                    .ThenBy(row => row.Key.Shared, StringComparer.Ordinal))
                .Select((row, index) => FormatCells(row, rank: Format(index + 1), meanScore: row.FormatMeanScore())),
            .. isRanked[false].Select(row => FormatCells(row, rank: NoValue, meanScore: NoValue)),
        ];
    }

    private static string[] FormatCells(Row row, string rank, string meanScore) =>
    [
        rank,
        row.Key.Setup,
        Name(row.Key.Place),
        meanScore,
        FormatTokens(row.Tokens / row.Runs),
        row.FormatRuns(),
        Format(row.NotScored),
        ShortKey(row.Key.Shared),
    ];

    private static string SayApprovedMean(ReportInputs inputs) =>
        $"Approved specs: mean score {FormatAverage(inputs.ApprovedSpecScores.Select(score => score.Score.Mean))} "
        + $"({Format(inputs.ApprovedSpecScores.Count)} of {Format(inputs.TicketCount)} scored)";

    private sealed record RowKey(string Setup, BuildPlace Place, string Shared);

    private sealed record Row(RowKey Key, int Runs, int RunsDue, int NotScored, decimal Points, long Tokens)
    {
        public int Deciding { get; init; }

        public decimal TieTokens { get; init; }

        public bool IsRanked => Deciding == RunsDue && NotScored == 0;

        public string FormatRuns()
        {
            string made = $"{Format(Deciding)} of {Format(RunsDue)}";
            return Runs == Deciding ? made : $"{made}, +{Format(Runs - Deciding)}";
        }

        public string FormatMeanScore() =>
            (Points / RunsDue).ToString("0.00", CultureInfo.InvariantCulture);
    }
}
