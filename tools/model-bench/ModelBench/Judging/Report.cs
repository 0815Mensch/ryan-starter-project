using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static class Report
{
    public const string FileName = "report.md";

    private const int ShownKeyLength = 8;

    private const string NoneNamed = "none";

    private const string TierHeader = "Tier";

    private const string Dollars = "0.0000";

    internal const string CostNote = "Cost is Claude Code's figure at API prices: a measure of usage, not money paid.";

    private static readonly Column<Row>[] RunColumns =
    [
        .. IdentifyBy<Row>(row => row.Key),
        new Column<Row>("Passed", row => $"{Format(row.Runs.Count(run => run.IsPassed))} of {Format(row.Runs.Count)}"),
        new Column<Row>("Passed, not followed", CountNotFollowed),
        new Column<Row>("Runs made", row => Format(row.Runs.Count)),
        new Column<Row>("Regraded", row => row.Runs.Any(run => run.RegradedFrom.Length > 0) ? "yes" : "no"),
        new Column<Row>("Runs with refused calls", row => Format(row.Runs.Count(run => run.Flags.Count > 0))),
        new Column<Row>("Check failures", row => Format(row.Runs.Count(HasFailedCheck))),
        new Column<Row>("Failures", row => RunFigures.ListFailures(row.Runs)),
        new Column<Row>("Wrapper versions", row => ListVersions(row.Runs.SelectMany(run => run.Versions))),
        new Column<Row>("Ollama versions", row => ListDistinct(row.Runs.SelectMany(run => run.OllamaVersions))),
        new Column<Row>("Subagent models", row => ListSubagentModels(row.Runs)),
        new Column<Row>("Review method", row => NameMethod(Setup.FromFolderName(row.Key.Setup))),
        new Column<Row>("Reviews", row => Join(ReviewCounts.ListPerRun(row.Runs))),
        new Column<Row>("Score", FormatScore),
        new Column<Row>("Minutes per run", row => RunFigures.FormatMeanMinutes(row.Runs)),
        new Column<Row>("Reference score", row => FormatAverage(row.Scores.Select(score => score.Reference.Mean))),
        new Column<Row>("Judge", row => ListJudges(row.Scores.Select(score => score.Change.JudgeModel))),
    ];

    internal static readonly Column<ReviewRow>[] ReviewColumns =
    [
        new Column<ReviewRow>("Setup", row => row.Key.Setup),
        new Column<ReviewRow>("Found", row => row.Figures.Found),
        new Column<ReviewRow>("Found, rated too low", row => row.Figures.FoundRatedTooLow),
        new Column<ReviewRow>("Unmatched", row => Format(row.Figures.Unmatched)),
        new Column<ReviewRow>("False alarms", row => row.Figures.FalseAlarms),
        new Column<ReviewRow>("Not clean, valid finding", row => row.Figures.NotCleanWithValidFinding),
        new Column<ReviewRow>("Invented", row => Format(row.Figures.Invented)),
        new Column<ReviewRow>("Failed", row => Format(row.Figures.Failed)),
        new Column<ReviewRow>("Unjudged", row => Format(row.Figures.Unjudged)),
        new Column<ReviewRow>("Failures", ListReviewFailures),
        new Column<ReviewRow>(
            "Wrapper versions",
            row => ListVersions(row.Reviews.SelectMany(judged => judged.Review.Versions))),
        new Column<ReviewRow>(
            "Ollama versions",
            row => ListDistinct(row.Reviews.SelectMany(judged => judged.Review.OllamaVersions))),
        new Column<ReviewRow>(
            "Minutes per review",
            row => RunFigures.FormatMeanMinutes(row.Reviews.Select(judged => judged.Review.WallTime))),
        new Column<ReviewRow>("Judge", row => ListJudges(row.Reviews.SelectMany(judged => judged.JudgeModels))),
        new Column<ReviewRow>("Built", row => Name(row.Key.Place)),
        new Column<ReviewRow>("Key", row => ShortKey(row.Key.Shared)),
    ];

    internal static readonly Column<CaseRow>[] CaseColumns =
    [
        new Column<CaseRow>("Case", line => line.Case),
        new Column<CaseRow>("Found", line => FormatCaseFound(line.Row)),
        .. IdentifyReviewBy<CaseRow>(line => line.Row.Key),
    ];

    internal static readonly Column<TokenLine<RowKey>>[] TokenColumns =
        [.. IdentifyBy<TokenLine<RowKey>>(line => line.Key), .. ModelTokenColumns<RowKey>()];

    internal static readonly Column<TokenLine<ReviewKey>>[] ReviewTokenColumns =
        [.. IdentifyReviewBy<TokenLine<ReviewKey>>(line => line.Key), .. ModelTokenColumns<ReviewKey>()];

    private static Column<TokenLine<TKey>>[] ModelTokenColumns<TKey>() =>
    [
        new Column<TokenLine<TKey>>("Role", line => line.Role),
        new Column<TokenLine<TKey>>("Model", line => line.Model),
        new Column<TokenLine<TKey>>("Input", line => line.FormatMean(line.Total.Input)),
        new Column<TokenLine<TKey>>("Output", line => line.FormatMean(line.Total.Output)),
        new Column<TokenLine<TKey>>("Cache write", line => line.FormatMean(line.Total.CacheWrite)),
        new Column<TokenLine<TKey>>("Cache read", line => line.FormatMean(line.Total.CacheRead)),
        new Column<TokenLine<TKey>>("Cost in USD", FormatCost),
    ];

    public static string Write(ReportInputs inputs)
    {
        ILookup<bool, RunResult> isCurrent = inputs.Results.ToLookup(inputs.IsCurrent);
        Dictionary<RunResult, RunScore> scores = inputs.Scores.ToDictionary(score => score.Run);
        Row[] rows = GroupRows(isCurrent[true], scores);
        string[] reviews = [.. WriteReviews(inputs)];
        string specTest = SpecReport.Write(inputs);
        string specReviewTest = SpecReviewReport.Write(inputs);
        bool hasOtherParts = reviews.Length > 0 || specTest.Length > 0 || specReviewTest.Length > 0;
        string[] blocks =
        [
            "# Model benchmark report",
            .. SayLeftOut(isCurrent[false]),
            WritingLeaderboard.Write([.. isCurrent[true]], scores),
            .. rows.Length == 0 && hasOtherParts ? [] : WriteTables(rows),
            .. ReferenceSpread.Write("## Reference scores", inputs.ReferenceScores),
            .. LocalRunNotes.ListLoads(isCurrent[true]),
            .. reviews,
            specTest,
            specReviewTest,
            .. FallbackNotes.ListRefused(inputs),
            .. ReportCalls.Refused(inputs, isCurrent[true]),
            .. ReportCalls.Holes(inputs.Holes),
        ];
        return string.Join("\n\n", blocks.Where(block => block.Length > 0)) + "\n";
    }

    private static IEnumerable<string> SayLeftOut(IEnumerable<RunResult> outdated) =>
        SayLeftOut("Left out", outdated.Select(run => run.Ticket));

    internal static IEnumerable<string> SayLeftOut(string what, IEnumerable<string> tickets) =>
        tickets
            .GroupBy(ticket => ticket, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group =>
                $"{what}, as the ticket has changed or is gone: {group.Key} (runs: {Format(group.Count())})");

    private static string[] WriteTables(Row[] rows) =>
        rows.Length == 0
            ? ["No results to show."]
            :
            [
                "## Runs",
                FormatTable(RunColumns, rows),
                "## Tokens per run",
                CostNote,
                FormatTable(
                    TokenColumns,
                    rows.SelectMany(row => SumTokens(row.Key, row.Runs.Select(run => run.Usage)))),
            ];

    private static IEnumerable<string> WriteReviews(ReportInputs inputs)
    {
        JudgedReviews judged =
            JudgedReviews.Of(inputs.Reviews, inputs.CurrentCaseKeys, inputs.Matches, inputs.Checks);
        return
        [
            .. SayLeftOutReviews("Left out", judged.Outdated),
            .. WriteReviewTables(judged.Current, inputs.ReviewsDue),
        ];
    }

    internal static IEnumerable<string> SayLeftOutReviews(string what, IEnumerable<ReviewResult> outdated) =>
        outdated
            .GroupBy(review => $"{review.Ticket} {review.Case}", StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group =>
                $"{what}, as the case has changed or is gone: {group.Key} (reviews: {Format(group.Count())})");

    private static string[] WriteReviewTables(IReadOnlyList<JudgedReview> reviews, int reviewsDue)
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
            ];
    }

    internal static IEnumerable<CaseRow> SplitByCase(IEnumerable<JudgedReview> reviews) =>
        reviews
            .Where(review => review.IsPlanted)
            .GroupBy(review => $"{review.Review.Ticket} {review.Review.Case}", StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .SelectMany(group => GroupReviews(group).Select(row => new CaseRow(group.Key, row)));

    internal static IEnumerable<ReviewRow> GroupReviews(IEnumerable<JudgedReview> reviews) =>
        reviews
            .GroupBy(judged => new ReviewKey(
                judged.Review.Setup,
                judged.Review.Place,
                judged.Review.Key.Shared))
            .Select(group => new ReviewRow(group.Key, [.. group]))
            .OrderBy(row => row.Key.Setup, StringComparer.Ordinal)
            .ThenBy(row => row.Key.Place)
            .ThenBy(row => row.Key.Shared, StringComparer.Ordinal);

    private static string FormatCaseFound(ReviewRow row) => row.Figures.Unjudged == 0
        ? row.Figures.Found
        : $"{row.Figures.Found} ({Format(row.Figures.Unjudged)} unjudged)";

    private static string ListReviewFailures(ReviewRow row) =>
        Join(row.Figures.FailureNames
            .GroupBy(name => name, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key} {Format(group.Count())}"));

    private static Row[] GroupRows(
        IEnumerable<RunResult> results,
        Dictionary<RunResult, RunScore> scores) =>
    [
        .. Order(
            results
                .GroupBy(run => new RowKey(run.Tier, run.Setup, run.Place, run.Key.Shared))
                .Select(group => new Row(group.Key, [.. group], PickScores(group, scores))),
            row => row.Key),
    ];

    internal static IEnumerable<T> Order<T>(IEnumerable<T> rows, Func<T, RowKey> key) =>
        rows
            .OrderBy(row => key(row).Tier)
            .ThenBy(row => key(row).Setup, StringComparer.Ordinal)
            .ThenBy(row => key(row).Place)
            .ThenBy(row => key(row).Shared, StringComparer.Ordinal);

    private static RunScore[] PickScores(IEnumerable<RunResult> runs, Dictionary<RunResult, RunScore> scores) =>
        [.. runs.Where(scores.ContainsKey).Select(run => scores[run])];

    internal static IEnumerable<TokenLine<RowKey>> SumTokens(
        RowKey key,
        IEnumerable<IReadOnlyList<RoleUsage>> usagesOfRuns)
    {
        IReadOnlyList<RoleUsage>[] runs = [.. usagesOfRuns];
        RoleUsage[] usages = [.. runs.SelectMany(run => run)];
        IEnumerable<TokenLine<RowKey>> roles = TokenLines.SumPerRole(key, usages, runs.Length);
        return Setup.FromFolderName(key.Setup).UsesSkills
            ? roles.Append(TokenLines.SumWholeRuns(key, usages, runs.Length))
            : roles;
    }

    internal static IEnumerable<TokenLine<ReviewKey>> SumTokens(ReviewRow row) =>
        TokenLines.SumPerRole(
            row.Key,
            [.. row.Reviews.SelectMany(review => review.Review.Usage)],
            row.Reviews.Count);

    internal static Column<T>[] IdentifyBy<T>(Func<T, RowKey> key) =>
    [
        new Column<T>("Setup", line => key(line).Setup),
        new Column<T>(TierHeader, line => Format(key(line).Tier)),
        new Column<T>("Built", line => Name(key(line).Place)),
        new Column<T>("Key", line => ShortKey(key(line).Shared)),
    ];

    private static Column<T>[] IdentifyReviewBy<T>(Func<T, ReviewKey> key) =>
    [
        new Column<T>("Setup", line => key(line).Setup),
        new Column<T>("Built", line => Name(key(line).Place)),
        new Column<T>("Key", line => ShortKey(key(line).Shared)),
    ];

    internal static string ShortKey(string shared) => string.Concat(shared.Take(ShownKeyLength));

    private static string FormatScore(Row row)
    {
        string mean = FormatAverage(row.Scores.Select(score => score.Change.Mean));
        int passed = row.Runs.Count(run => run.IsPassed);
        return row.Scores.Count == 0 || row.Scores.Count == passed
            ? mean
            : $"{mean} ({Format(row.Scores.Count)} of {Format(passed)} scored)";
    }

    internal static string FormatAverage(IEnumerable<decimal> means) =>
        means.Any() ? means.Average().ToString("0.00", CultureInfo.InvariantCulture) : NoneNamed;

    private static string CountNotFollowed(Row row) =>
        Setup.FromFolderName(row.Key.Setup).UsesSkills
            ? Format(row.Runs.Count(run => run.IsPassed && !run.WorkflowFollowed))
            : "none";

    private static bool HasFailedCheck(RunResult run) => !run.HasPassedCheck && !RunResult.IsSessionLimit(run.Reason);

    internal static string ListJudges(IEnumerable<string> models) => ListDistinct(models);

    private static string ListVersions(IEnumerable<WrapperVersion> versions) =>
        ListDistinct(versions.Select(version => $"{Name(version.Role)} {version.Version}"));

    private static string ListDistinct(IEnumerable<string> names) =>
        Join(names.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    private static string ListSubagentModels(IReadOnlyList<RunResult> runs) =>
        Join(runs.SelectMany(FindSubagentModels).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    private static IEnumerable<string> FindSubagentModels(RunResult run)
    {
        Setup setup = Setup.FromFolderName(run.Setup);
        return run.Usage
            .Where(usage => !usage.Model.Contains(setup.ModelOf(usage.Role).Name, StringComparison.Ordinal))
            .Select(usage => usage.Model);
    }

    internal static string NameMethod(Setup setup) => setup.UsesSkills ? Name(setup.Method) : NoneNamed;

    private static string FormatCost<TKey>(TokenLine<TKey> line)
    {
        string mean = line.FormatMean(line.Total.CostUsd, Dollars);
        return (line.HasCost, line.HoldsCutOffRun) switch
        {
            (false, _) => NoneNamed,
            (true, true) => $"{mean} (too low)",
            (true, false) => mean,
        };
    }

    private static string Join(IEnumerable<string> names)
    {
        string joined = string.Join(", ", names);
        return joined.Length == 0 ? NoneNamed : joined;
    }

    internal static string Name<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();

    private static string Format(int number) => number.ToString(CultureInfo.InvariantCulture);

    internal static string FormatTable<T>(Column<T>[] columns, IEnumerable<T> lines) =>
        RunFigures.FormatTable(
            [.. columns.Select(column => column.Header)],
            lines.Select(line => (string[])[.. columns.Select(column => column.Cell(line))]));

    internal sealed record Column<T>(string Header, Func<T, string> Cell);

    internal sealed record RowKey(int Tier, string Setup, BuildPlace Place, string Shared);

    internal sealed record ReviewKey(string Setup, BuildPlace Place, string Shared);

    private sealed record Row(RowKey Key, IReadOnlyList<RunResult> Runs, IReadOnlyList<RunScore> Scores);

    internal sealed record ReviewRow(ReviewKey Key, IReadOnlyList<JudgedReview> Reviews)
    {
        public ReviewFigures Figures => new ReviewFigures(Reviews);
    }

    internal sealed record CaseRow(string Case, ReviewRow Row);
}
