using ModelBench.Running;
using ModelBench.Sessions;
using static ModelBench.Judging.Report;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

public static class SpecReport
{
    private static readonly Column<Row>[] Columns =
    [
        .. IdentifyBy<Row>(row => row.Key),
        new Column<Row>("Runs made", row => Format(row.Runs.Count)),
        new Column<Row>("Runs with a spec", row => Format(row.CountWithSpec())),
        new Column<Row>("Failures", row => ListFailures(row.Runs.Select(run => run.Reason))),
        new Column<Row>("Mean score of scored runs", FormatScore),
        new Column<Row>(
            "Spec review not finished",
            row => Format(row.Runs.Count(run => !run.HasFinishedSpecReview))),
        new Column<Row>("Runs with refused calls", row => Format(row.Runs.Count(run => run.Flags.Count > 0))),
        new Column<Row>("Review method", row => NameMethod(Setup.FromFolderName(row.Key.Setup))),
        new Column<Row>("Reviews", ListReviews),
        new Column<Row>("Minutes per run", row => FormatMeanMinutes(row.Runs.Select(run => run.WallTime))),
        new Column<Row>("Judge", row => ListJudges(row.Scores.Select(score => score.Spec.JudgeModel))),
    ];

    public static string Write(ReportInputs inputs)
    {
        ILookup<bool, SpecResult> isCurrent = inputs.SpecRuns.ToLookup(inputs.IsCurrent);
        Dictionary<SpecResult, SpecRunScore> scores = inputs.SpecScores.ToDictionary(score => score.Run);
        Row[] rows = GroupRows(isCurrent[true], scores);
        string[] blocks =
        [
            SpecLeaderboard.Write(isCurrent[true], inputs),
            .. SayLeftOut("Left out of the spec test", isCurrent[false].Select(run => run.Ticket)),
            .. WriteTables(rows),
            .. ReferenceSpread.Write("### Approved spec scores", inputs.ApprovedSpecScores),
            .. LocalRunNotes.ListLoads("### Local models of the spec test", isCurrent[true].Select(LoadedRun.Of)),
            .. DetailTable.Write(
                "### Every spec run",
                isCurrent[true].Select(run => DetailLines.Of(run, scores.GetValueOrDefault(run)))),
        ];
        string[] shown = [.. blocks.Where(block => block.Length > 0)];
        return shown.Length == 0 ? "" : string.Join("\n\n", ["## Spec test", .. shown]);
    }

    private static string[] WriteTables(Row[] rows) =>
        rows.Length == 0
            ? []
            :
            [
                "### Spec runs per tier",
                FormatTable(Columns, rows),
                "### Tokens per spec run",
                CostNote,
                FormatTable(
                    TokenColumns,
                    rows.SelectMany(row => SumTokens(row.Key, row.Runs.Select(run => run.Usage)))),
            ];

    private static Row[] GroupRows(
        IEnumerable<SpecResult> runs,
        Dictionary<SpecResult, SpecRunScore> scores) =>
    [
        .. Order(
            runs
                .GroupBy(run => new RowKey(run.Tier, run.Setup, run.Place, run.Key.Shared))
                .Select(group => new Row(
                    group.Key,
                    [.. group],
                    Scores: [.. group.Where(scores.ContainsKey).Select(run => scores[run])])),
            row => row.Key),
    ];

    private static string FormatScore(Row row)
    {
        string mean = FormatAverage(row.Scores.Select(score => score.Spec.Mean));
        return row.CountWithSpec() == 0
            ? mean
            : $"{mean} ({Format(row.Scores.Count)} of {Format(row.CountWithSpec())} scored)";
    }

    private static string ListReviews(Row row) =>
        Join(ReviewCounts.ListPerRun(
            row.Runs.Select(run => new RunReviews(run.Ticket, run.Repeat, run.ReviewKinds))));

    private sealed record Row(RowKey Key, IReadOnlyList<SpecResult> Runs, IReadOnlyList<SpecRunScore> Scores)
    {
        public int CountWithSpec() => Runs.Count(run => run.Reason == FailReason.None);
    }
}
