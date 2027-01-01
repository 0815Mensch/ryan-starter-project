using System.Globalization;
using static ModelBench.Judging.Report;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

public static class SpecReviewReport
{
    private const string Heading = "## Spec review test";

    private const decimal PointsRatedTooLow = 0.5m;

    public static string Write(ReportInputs inputs)
    {
        JudgedReviews judged =
            JudgedReviews.Of(inputs.SpecReviews, inputs.CurrentCaseKeys, inputs.Matches, inputs.Checks);
        string[] blocks =
        [
            .. SayLeftOutReviews("Left out of the spec review test", judged.Outdated),
            .. WriteTables(judged.Current, inputs.SpecReviewsDue),
        ];
        return blocks.Length == 0 ? "" : string.Join("\n\n", [Heading, .. blocks]);
    }

    private static string[] WriteTables(IReadOnlyList<JudgedReview> reviews, int reviewsDue)
    {
        ReviewRow[] rows = [.. GroupReviews(reviews)];
        return rows.Length == 0
            ? []
            :
            [
                "### Spec review leaderboard",
                FormatTable(ListColumns(reviewsDue), Rank(rows, reviewsDue)),
                "### Planted defects found per case",
                FormatTable(CaseColumns, SplitByCase(reviews)),
                "### Tokens per review",
                CostNote,
                FormatTable(ReviewTokenColumns, rows.SelectMany(SumTokens)),
            ];
    }

    private static Column<Standing>[] ListColumns(int reviewsDue) =>
    [
        new Column<Standing>("Rank", line => line.RankCell),
        new Column<Standing>("Score", line => line.ScoreCell),
        .. ReviewColumns.Select(column => new Column<Standing>(column.Header, line => column.Cell(line.Row))),
        new Column<Standing>("Reviews", line => $"{Format(line.Row.Reviews.Count)} of {Format(reviewsDue)}"),
        new Column<Standing>("Tokens per review", line => FormatTokens(CountTokens(line.Row) / line.Row.Reviews.Count)),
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
                    RankCell: Format(index + 1),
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
