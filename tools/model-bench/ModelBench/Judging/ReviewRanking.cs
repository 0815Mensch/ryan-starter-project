using System.Globalization;
using ModelBench.Sessions;
using static ModelBench.Judging.Report;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

internal static class ReviewRanking
{
    private const decimal PointsRatedTooLow = 0.5m;

    public static string FormatLeaderboard(IReadOnlyList<ReviewRow> byName, int reviewsDue) => FormatTable(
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
        new Column<ReviewRow>(
            "Reviews",
            row => string.Create(CultureInfo.InvariantCulture, $"{row.Reviews.Count} of {reviewsDue}")),
        new Column<ReviewRow>("Tokens per review", row => FormatTokens(CountTokens(row) / row.Reviews.Count)),
    ];

    private static Standing[] Rank(IReadOnlyList<ReviewRow> byName, int reviewsDue)
    {
        ILookup<bool, ReviewRow> isRanked =
            byName.ToLookup(row => row.Reviews.Count == reviewsDue && row.Figures.Unjudged == 0);
        return
        [
            .. isRanked[true]
                .OrderByDescending(Score)
                .ThenBy(row => row.Reviews.Count(review => review.IsRejected))
                .ThenBy(row => row.Figures.Failed)
                .ThenBy(row => row.Figures.Unmatched)
                .ThenBy(CountTokens)
                .Select((row, index) => new Standing(
                    row,
                    RankCell: (index + 1).ToString(CultureInfo.InvariantCulture),
                    ScoreCell: Score(row).ToString("0.0", CultureInfo.InvariantCulture))),
            .. isRanked[false].Select(row => new Standing(row, RankCell: NoValue, ScoreCell: NoValue)),
        ];
    }

    private static decimal Score(ReviewRow row) =>
        row.Reviews.Count(review => review.IsPlanted && review.HasFound)
        + (PointsRatedTooLow * row.Reviews.Count(review => review.IsPlanted && review.IsRatedTooLow))
        - row.Reviews.Count(review => review.IsRejected);

    private static long CountTokens(ReviewRow row) =>
        row.Reviews.SelectMany(review => review.Review.Usage).Sum(usage => usage.Tokens.CountAll());

    private sealed record Standing(ReviewRow Row, string RankCell, string ScoreCell);
}
