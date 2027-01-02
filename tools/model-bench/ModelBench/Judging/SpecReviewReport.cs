using static ModelBench.Judging.Report;

namespace ModelBench.Judging;

public static class SpecReviewReport
{
    private const string Heading = "## Spec review test";

    public static string Write(ReportInputs inputs)
    {
        JudgedReviews judged =
            JudgedReviews.Of(inputs.SpecReviews, inputs.CurrentCaseKeys, inputs.Matches, inputs.Checks);
        string[] blocks =
        [
            .. ReviewReport.SayLeftOut("Left out of the spec review test", judged.Outdated),
            .. WriteTables(judged.Current, inputs.SpecReviewsDue),
            .. LocalRunNotes.ListLoads(
                "### Local models of the spec review test",
                judged.Current.Select(one => LoadedRun.Of(one.Review))),
            .. DetailTable.Write("### Every spec review", judged.Current.Select(DetailLines.Of)),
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
                ReviewRanking.FormatLeaderboard(rows, reviewsDue),
                "### Planted defects found per case",
                FormatTable(CaseColumns, SplitByCase(reviews)),
                "### Tokens per review",
                CostNote,
                FormatTable(ReviewTokenColumns, rows.SelectMany(SumTokens)),
                .. UnreadFindings.Say(reviews),
            ];
    }
}
