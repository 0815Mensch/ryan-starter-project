using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;
using static ModelBench.Judging.Report;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

internal static class DetailTable
{
    private const string CaseHeader = "Case";

    private static readonly Column<DetailLine>[] Columns =
    [
        new Column<DetailLine>("Setup", line => line.Setup),
        new Column<DetailLine>("Ticket", line => line.Ticket),
        new Column<DetailLine>(CaseHeader, line => line.Case),
        new Column<DetailLine>("Run", line => Format(line.Run)),
        new Column<DetailLine>("Result", line => line.Result),
        new Column<DetailLine>("Score", line => line.Score),
        new Column<DetailLine>("Minutes", line => FormatMeanMinutes([line.WallTime])),
        new Column<DetailLine>("Tokens", line => FormatTokens(line.Tokens)),
        new Column<DetailLine>("Judge", line => line.Judge),
        new Column<DetailLine>("Built", line => Name(line.Place)),
        new Column<DetailLine>("Key", line => ShortKey(line.Shared)),
    ];

    public static string[] Write(string heading, IEnumerable<DetailLine> lines)
    {
        DetailLine[] ordered =
        [
            .. lines
                .OrderBy(line => line.Setup, StringComparer.Ordinal)
                .ThenBy(line => line.Ticket, StringComparer.Ordinal)
                .ThenBy(line => line.Case, StringComparer.Ordinal)
                .ThenBy(line => line.Run)
                .ThenBy(line => line.Place)
                .ThenBy(line => line.Shared, StringComparer.Ordinal),
        ];
        bool hasCases = Array.Exists(ordered, line => line.Case.Length > 0);
        Column<DetailLine>[] columns = [.. Columns.Where(column => hasCases || column.Header != CaseHeader)];
        return ordered.Length == 0 ? [] : [heading, FormatTable(columns, ordered)];
    }
}

internal sealed record DetailLine(
    string Setup,
    string Ticket,
    string Case,
    int Run,
    string Result,
    string Score,
    TimeSpan WallTime,
    long Tokens,
    string Judge,
    BuildPlace Place,
    string Shared);

internal static class DetailLines
{
    public static DetailLine Of(RunResult run, RunScore? score) => new DetailLine(
        Setup: run.Setup,
        Ticket: run.Ticket,
        Case: "",
        Run: run.Repeat,
        Result: NameResult(run),
        Score: score is null ? NoValue : FormatScore(score.Change),
        WallTime: run.WallTime,
        Tokens: CountTokens(run.Usage),
        Judge: ListJudges(score is null ? [] : [score.Change.JudgeModel]),
        Place: run.Place,
        Shared: run.Key.Shared);

    public static DetailLine Of(SpecResult run, SpecRunScore? score) => new DetailLine(
        Setup: run.Setup,
        Ticket: run.Ticket,
        Case: "",
        Run: run.Repeat,
        Result: NameResult(run),
        Score: FormatScore(run, score),
        WallTime: run.WallTime,
        Tokens: CountTokens(run.Usage),
        Judge: ListJudges(score is null ? [] : [score.Spec.JudgeModel]),
        Place: run.Place,
        Shared: run.Key.Shared);

    public static DetailLine Of(JudgedReview judged) => new DetailLine(
        Setup: judged.Review.Setup,
        Ticket: judged.Review.Ticket,
        Case: judged.Review.Case,
        Run: judged.Review.Repeat,
        Result: NameResult(judged),
        Score: judged.IsUnjudged
            ? NoValue
            : ReviewRanking.CountPoints(judged).ToString("0.0#", CultureInfo.InvariantCulture),
        WallTime: judged.Review.WallTime,
        Tokens: CountTokens(judged.Review.Usage),
        Judge: ListJudges(judged.JudgeModels),
        Place: judged.Review.Place,
        Shared: judged.Review.Key.Shared);

    private static string NameResult(RunResult run) => run switch
    {
        { IsPassed: true, WorkflowFollowed: false } when Setup.FromFolderName(run.Setup).UsesSkills =>
            "passed, not followed",
        { IsPassed: true } => "passed",
        { Reason: FailReason.None } => "failed",
        _ => $"failed: {run.Reason}",
    };

    private static string NameResult(SpecResult run) => run switch
    {
        { Reason: not FailReason.None } => $"failed: {run.Reason}",
        { HasFinishedSpecReview: false } => "spec, review not finished",
        _ => "spec",
    };

    private static string NameResult(JudgedReview judged) => judged switch
    {
        { IsFailed: true } => $"failed: {judged.FailureName}",
        { Review.Verdict: ReviewVerdict.Clean } => "clean",
        _ => "not clean",
    };

    private static string FormatScore(SpecResult run, SpecRunScore? score)
    {
        if (!SpecLeaderboard.NeedsScore(run))
        {
            return FormatMean(0);
        }

        return score is null ? NoValue : FormatScore(score.Spec);
    }

    private static string FormatScore(JudgedScore score) => FormatMean(score.Mean);

    private static string FormatMean(decimal mean) => mean.ToString("0.00", CultureInfo.InvariantCulture);

    private static long CountTokens(IReadOnlyList<RoleUsage> usage) => usage.Sum(one => one.Tokens.CountAll());
}
