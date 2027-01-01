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
        new Column<Row>("Mean score", FormatScore),
        new Column<Row>(
            "Spec review not finished",
            row => Format(row.Runs.Count(run => !run.HasFinishedSpecReview))),
        new Column<Row>("Runs with refused calls", row => Format(row.Runs.Count(run => run.Flags.Count > 0))),
        new Column<Row>("Review method", row => NameMethod(Setup.FromFolderName(row.Key.Setup))),
        new Column<Row>("Reviews", ListReviews),
    ];

    public static string Write(ReportInputs inputs)
    {
        ILookup<bool, SpecResult> isCurrent = inputs.SpecRuns.ToLookup(inputs.IsCurrent);
        Row[] rows = GroupRows(isCurrent[true], inputs.SpecScores.ToDictionary(score => score.Run));
        string[] blocks =
        [
            .. SayLeftOut("Left out of the spec test", isCurrent[false].Select(run => run.Ticket)),
            .. WriteTables(rows),
        ];
        return blocks.Length == 0 ? "" : string.Join("\n\n", ["## Spec test", .. blocks]);
    }

    private static string[] WriteTables(Row[] rows) =>
        rows.Length == 0
            ? []
            :
            [
                FormatTable(Columns, rows),
                "### Tokens per spec run",
                CostNote,
                FormatTable(TokenColumns, rows.SelectMany(SumTokens)),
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

    private static IEnumerable<TokenLine<RowKey>> SumTokens(Row row)
    {
        RoleUsage[] usages = [.. row.Runs.SelectMany(run => run.Usage)];
        return TokenLines.SumPerRole(row.Key, usages, row.Runs.Count)
            .Append(TokenLines.SumWholeRuns(row.Key, usages, row.Runs.Count));
    }

    private static string FormatScore(Row row)
    {
        string mean = FormatAverage(row.Scores.Select(score => score.Spec.Points));
        return row.CountWithSpec() == 0
            ? mean
            : $"{mean} ({Format(row.Scores.Count)} of {Format(row.CountWithSpec())} scored)";
    }

    private static string ListReviews(Row row) =>
        Join(row.Runs
            .OrderBy(run => run.Ticket, StringComparer.Ordinal)
            .ThenBy(run => run.Repeat)
            .Select(run => Format(run.ReviewKinds.Count)));

    private sealed record Row(RowKey Key, IReadOnlyList<SpecResult> Runs, IReadOnlyList<SpecRunScore> Scores)
    {
        public int CountWithSpec() => Runs.Count(run => run.Reason == FailReason.None);
    }
}
