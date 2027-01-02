using ModelBench.Running;
using static ModelBench.Judging.Report;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

internal static class ReviewReport
{
    public static IEnumerable<string> Write(ReportInputs inputs)
    {
        JudgedReviews judged =
            JudgedReviews.Of(inputs.Reviews, inputs.CurrentCaseKeys, inputs.Matches, inputs.Checks);
        return
        [
            .. SayLeftOut("Left out", judged.Outdated),
            .. WriteTables(judged.Current, inputs.ReviewsDue),
            .. LocalRunNotes.ListLoads(
                "## Local models of the review test",
                judged.Current.Select(one => LoadedRun.Of(one.Review))),
            .. DetailTable.Write("## Every review", judged.Current.Select(DetailLines.Of)),
        ];
    }

    public static IEnumerable<string> SayLeftOut(string what, IEnumerable<ReviewResult> outdated) =>
        outdated
            .GroupBy(review => $"{review.Ticket} {review.Case}", StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group =>
                $"{what}, as the case has changed or is gone: {group.Key} (reviews: {Format(group.Count())})");

    private static string[] WriteTables(IReadOnlyList<JudgedReview> reviews, int reviewsDue)
    {
        ReviewRow[] rows = [.. GroupReviews(reviews)];
        return rows.Length == 0
            ? []
            :
            [
                .. ReviewRanking.WriteStandings(rows, reviewsDue),
                .. JudgedReviews.SayNotRun(reviews),
                "## Planted defects found per case",
                FormatTable(CaseColumns, SplitByCase(reviews)),
                "## Tokens per review",
                CostNote,
                FormatTable(ReviewTokenColumns, rows.SelectMany(SumTokens)),
                .. UnreadFindings.Say(reviews),
            ];
    }
}
