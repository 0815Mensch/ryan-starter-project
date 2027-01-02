using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;
using static ModelBench.Judging.Report;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

internal static class ReviewRanking
{
    private const decimal PointsRatedTooLow = 0.5m;

    private const decimal PointsFoundButClean = 0.5m;

    private const int ComparedPlaces = 6;

    public static string FormatLeaderboard(IReadOnlyList<ReviewRow> byName, int reviewsDue)
    {
        string table = FormatRanked(byName, reviewsDue);
        bool hasFurther = RepeatWeighing.HasFurther(
            byName.SelectMany(row => row.Reviews).Select(judged => judged.Review.Repeat));
        return hasFurther ? $"{table}\n\n{RepeatWeighing.Note("case as 3 reviews")}" : table;
    }

    private static string FormatRanked(IReadOnlyList<ReviewRow> byName, int reviewsDue) => FormatTable(
        [
            new Column<Standing>("Rank", line => line.RankCell),
            new Column<Standing>("Score", line => line.ScoreCell),
            .. ListColumns(reviewsDue).Select(column =>
                new Column<Standing>(column.Header, line => column.Cell(line.Row))),
        ],
        Rank(byName, reviewsDue));

    public static IEnumerable<string> WriteStandings(IReadOnlyList<ReviewRow> byName, int reviewsDue)
    {
        ILookup<bool, ReviewRow> usesSkills =
            byName.ToLookup(row => Setup.FromFolderName(row.Key.Setup).UsesSkills);
        ReviewRow[] skilled = [.. usesSkills[true]];
        ReviewRow[] unskilled = [.. usesSkills[false]];
        if (skilled.Length > 0)
        {
            yield return "## Review leaderboard";
            yield return FormatLeaderboard(skilled, reviewsDue);
        }

        if (unskilled.Length > 0)
        {
            yield return "## Reviews without skills";
            yield return FormatTable(ListColumns(reviewsDue), unskilled);
        }
    }

    private static Column<ReviewRow>[] ListColumns(int reviewsDue) =>
    [
        .. ReviewColumns,
        new Column<ReviewRow>("Reviews", row => FormatMade(row, reviewsDue)),
        new Column<ReviewRow>("Tokens per review", row => FormatTokens(CountMeanTokens(row))),
    ];

    private static string FormatMade(ReviewRow row, int reviewsDue)
    {
        int due = CountOfDueRepeats(row);
        string made = $"{Format(due)} of {Format(reviewsDue)}";
        return due == row.Reviews.Count ? made : $"{made}, +{Format(row.Reviews.Count - due)}";
    }

    private static int CountOfDueRepeats(ReviewRow row) =>
        row.Reviews.Count(judged => judged.Review.Repeat <= ReviewRuns.Repeats);

    private static Standing[] Rank(IReadOnlyList<ReviewRow> byName, int reviewsDue)
    {
        ILookup<bool, ReviewRow> isRanked =
            byName.ToLookup(row => CountOfDueRepeats(row) == reviewsDue && row.Figures.Unjudged == 0);
        return
        [
            .. ScoreTies.Split(isRanked[true], Score, count: 1)
                .SelectMany(OrderTied)
                .Select((row, index) => new Standing(
                    row,
                    RankCell: Format(index + 1),
                    ScoreCell: Score(row).ToString("0.0#", CultureInfo.InvariantCulture))),
            .. isRanked[false].Select(row => new Standing(row, RankCell: NoValue, ScoreCell: NoValue)),
        ];
    }

    private static IEnumerable<ReviewRow> OrderTied(IEnumerable<ReviewRow> tied) => tied
        .OrderBy(row => SumPerCase(row, judged => judged.IsRejected ? 1 : 0))
        .ThenBy(row => SumPerCase(row, judged => judged.IsFailed ? 1 : 0))
        .ThenBy(row => SumPerCase(row, judged => judged.UnmatchedCount))
        .ThenBy(row => SumPerCase(row, CountTokens));

    private static long CountMeanTokens(ReviewRow row) => (long)row.Reviews.Sum(CountTokens) / row.Reviews.Count;

    private static decimal Score(ReviewRow row) => SumPerCase(row, CountPoints);

    private static decimal SumPerCase(ReviewRow row, Func<JudgedReview, decimal> count) => Math.Round(
        row.Reviews
            .GroupBy(judged => (judged.Review.Ticket, judged.Review.Case))
            .Sum(ofCase => ofCase.Sum(count) * ReviewRuns.Repeats / ofCase.Count()),
        ComparedPlaces);

    internal static decimal CountPoints(JudgedReview judged) => judged switch
    {
        { IsRejected: true } => -1,
        { IsPlanted: true, HasFound: true, Review.Verdict: ReviewVerdict.Clean } => PointsFoundButClean,
        { IsPlanted: true, HasFound: true } => 1,
        { IsPlanted: true, IsRatedTooLow: true } => PointsRatedTooLow,
        _ => 0,
    };

    private static decimal CountTokens(JudgedReview judged) =>
        judged.Review.Usage.Sum(usage => usage.Tokens.CountAll());

    private sealed record Standing(ReviewRow Row, string RankCell, string ScoreCell);
}
