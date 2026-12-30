using System.Globalization;
using ModelBench.Copies;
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

    private const string CostNote = "Cost is Claude Code's figure at API prices: a measure of usage, not money paid.";

    private static readonly Column<Row>[] RunColumns =
    [
        .. IdentifyBy<Row>(row => row.Key),
        new Column<Row>("Passed", row => $"{Format(row.Runs.Count(run => run.IsPassed))} of {Format(row.Runs.Count)}"),
        new Column<Row>("Passed, not followed", CountNotFollowed),
        new Column<Row>("Runs made", row => Format(row.Runs.Count)),
        new Column<Row>("Regraded", row => row.Runs.Any(run => run.RegradedFrom.Length > 0) ? "yes" : "no"),
        new Column<Row>("Flagged", row => Format(row.Runs.Count(run => run.Flags.Count > 0))),
        new Column<Row>("Flagged, both grades passed", row => Format(row.Runs.Count(IsFlaggedOnly))),
        new Column<Row>("Check failures", row => Format(row.Runs.Count(HasFailedCheck))),
        new Column<Row>("Failures", row => ListFailures(row.Runs)),
        new Column<Row>("Wrapper versions", row => ListVersions(row.Runs.SelectMany(run => run.Versions))),
        new Column<Row>("Ollama versions", row => ListDistinct(row.Runs.SelectMany(run => run.OllamaVersions))),
        new Column<Row>("Subagent models", row => ListSubagentModels(row.Runs)),
        new Column<Row>("Review method", row => NameMethod(Setup.FromFolderName(row.Key.Setup))),
        new Column<Row>("Reviews", row => Join(ReviewCounts.ListPerRun(row.Runs))),
        new Column<Row>("Score", FormatScore),
        new Column<Row>("Reference score", row => FormatAverage(row.Scores.Select(score => score.Reference.Points))),
        new Column<Row>("Judge", row => Join(row.Scores.Select(score => score.Change.JudgeModel).Distinct())),
    ];

    private static readonly Column<ReviewRow>[] ReviewColumns =
    [
        new Column<ReviewRow>("Setup", row => row.Key.Setup),
        new Column<ReviewRow>("Found", row => row.Figures.Found),
        new Column<ReviewRow>("Unmatched", row => Format(row.Figures.Unmatched)),
        new Column<ReviewRow>("Wrongly not clean", row => row.Figures.WronglyNotClean),
        new Column<ReviewRow>("Failed", row => Format(row.Figures.Failed)),
        new Column<ReviewRow>("Unjudged", row => Format(row.Figures.Unjudged)),
        new Column<ReviewRow>("Failures", ListReviewFailures),
        new Column<ReviewRow>(
            "Wrapper versions",
            row => ListVersions(row.Reviews.SelectMany(judged => judged.Review.Versions))),
        new Column<ReviewRow>(
            "Ollama versions",
            row => ListDistinct(row.Reviews.SelectMany(judged => judged.Review.OllamaVersions))),
        new Column<ReviewRow>("Built", row => Name(row.Key.Place)),
        new Column<ReviewRow>("Key", row => ShortKey(row.Key.Shared)),
    ];

    private static readonly Column<CaseRow>[] CaseColumns =
    [
        new Column<CaseRow>("Case", line => line.Case),
        new Column<CaseRow>("Found", line => FormatCaseFound(line.Row)),
        .. IdentifyReviewBy<CaseRow>(line => line.Row.Key),
    ];

    private static readonly Column<TokenLine<RowKey>>[] TokenColumns =
        [.. IdentifyBy<TokenLine<RowKey>>(line => line.Key), .. ModelTokenColumns<RowKey>()];

    private static readonly Column<TokenLine<ReviewKey>>[] ReviewTokenColumns =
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
        ILookup<bool, RunResult> isCurrent = inputs.Results.ToLookup(run =>
            inputs.CurrentTicketKeys.TryGetValue(run.Ticket, out string? key) && key == run.Key.Ticket);
        Row[] rows = GroupRows(isCurrent[true], inputs.Scores.ToDictionary(score => score.Run));
        string[] reviews = [.. WriteReviews(inputs)];
        string[] blocks =
        [
            "# Model benchmark report",
            .. SayLeftOut(isCurrent[false]),
            .. rows.Length == 0 && reviews.Length > 0 ? [] : WriteTables(rows),
            .. reviews,
        ];
        return string.Join("\n\n", blocks) + "\n";
    }

    private static IEnumerable<string> SayLeftOut(IEnumerable<RunResult> outdated) =>
        outdated
            .GroupBy(run => run.Ticket, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group =>
                $"Left out, as the ticket has changed or is gone: {group.Key} (runs: {Format(group.Count())})");

    private static string[] WriteTables(Row[] rows) =>
        rows.Length == 0
            ? ["No results to show."]
            :
            [
                "## Runs",
                FormatTable(RunColumns, rows),
                "## Tokens per run",
                CostNote,
                FormatTable(TokenColumns, rows.SelectMany(SumTokens)),
            ];

    private static IEnumerable<string> WriteReviews(ReportInputs inputs)
    {
        JudgedReviews judged = JudgedReviews.Of(inputs.Reviews, inputs.CurrentCaseKeys, inputs.Matches);
        return [.. SayLeftOutReviews(judged.Outdated), .. WriteReviewTables(judged.Current)];
    }

    private static IEnumerable<string> SayLeftOutReviews(IEnumerable<ReviewResult> outdated) =>
        outdated
            .GroupBy(review => $"{review.Ticket} {review.Case}", StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group =>
                $"Left out, as the case has changed or is gone: {group.Key} (reviews: {Format(group.Count())})");

    private static string[] WriteReviewTables(IReadOnlyList<JudgedReview> reviews)
    {
        ReviewRow[] rows = [.. GroupReviews(reviews)];
        CaseRow[] cases =
        [
            .. reviews
                .Where(review => review.IsPlanted)
                .GroupBy(review => $"{review.Review.Ticket} {review.Review.Case}", StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .SelectMany(group => GroupReviews(group).Select(row => new CaseRow(group.Key, row))),
        ];
        return rows.Length == 0
            ? []
            :
            [
                "## Reviews",
                FormatTable(ReviewColumns, rows),
                .. JudgedReviews.SayNotRun(reviews),
                "## Planted defects found per case",
                FormatTable(CaseColumns, cases),
                "## Tokens per review",
                CostNote,
                FormatTable(ReviewTokenColumns, rows.SelectMany(SumTokens)),
            ];
    }

    private static IEnumerable<ReviewRow> GroupReviews(IEnumerable<JudgedReview> reviews) =>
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
        .. results
            .GroupBy(run => new RowKey(run.Tier, run.Setup, run.Place, run.Key.Shared))
            .Select(group => new Row(group.Key, [.. group], PickScores(group, scores)))
            .OrderBy(row => row.Key.Tier)
            .ThenBy(row => row.Key.Setup, StringComparer.Ordinal)
            .ThenBy(row => row.Key.Place)
            .ThenBy(row => row.Key.Shared, StringComparer.Ordinal),
    ];

    private static RunScore[] PickScores(IEnumerable<RunResult> runs, Dictionary<RunResult, RunScore> scores) =>
        [.. runs.Where(scores.ContainsKey).Select(run => scores[run])];

    private static IEnumerable<TokenLine<RowKey>> SumTokens(Row row)
    {
        RoleUsage[] usages = [.. row.Runs.SelectMany(run => run.Usage)];
        IEnumerable<TokenLine<RowKey>> roles = TokenLines.SumPerRole(row.Key, usages, row.Runs.Count);
        return Setup.FromFolderName(row.Key.Setup).UsesSkills
            ? roles.Append(TokenLines.SumWholeRuns(row.Key, usages, row.Runs.Count))
            : roles;
    }

    private static IEnumerable<TokenLine<ReviewKey>> SumTokens(ReviewRow row) =>
        TokenLines.SumPerRole(
            row.Key,
            [.. row.Reviews.SelectMany(review => review.Review.Usage)],
            row.Reviews.Count);

    private static Column<T>[] IdentifyBy<T>(Func<T, RowKey> key) =>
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

    private static string ShortKey(string shared) => string.Concat(shared.Take(ShownKeyLength));

    private static string FormatScore(Row row)
    {
        string mean = FormatAverage(row.Scores.Select(score => score.Change.Points));
        int passed = row.Runs.Count(run => run.IsPassed);
        return row.Scores.Count == 0 || row.Scores.Count == passed
            ? mean
            : $"{mean} ({Format(row.Scores.Count)} of {Format(passed)} scored)";
    }

    private static string FormatAverage(IEnumerable<int> points) =>
        points.Any() ? points.Average().ToString("0.00", CultureInfo.InvariantCulture) : NoneNamed;

    private static string CountNotFollowed(Row row) =>
        Setup.FromFolderName(row.Key.Setup).UsesSkills
            ? Format(row.Runs.Count(run => run.IsPassed && !run.WorkflowFollowed))
            : "none";

    private static bool IsFlaggedOnly(RunResult run) =>
        run is { Flags.Count: > 0, HasPassedHidden: true, HasPassedCheck: true };

    private static bool HasFailedCheck(RunResult run) => !run.HasPassedCheck && !RunResult.IsSessionLimit(run.Reason);

    private static string ListFailures(IReadOnlyList<RunResult> runs) =>
        Join(runs
            .Where(run => run.Reason != FailReason.None)
            .GroupBy(run => run.Reason)
            .OrderBy(group => group.Key)
            .Select(group => $"{group.Key} {Format(group.Count())}"));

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

    private static string NameMethod(Setup setup) => setup.UsesSkills ? Name(setup.Method) : NoneNamed;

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

    private static string Name<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();

    private static string Format(int number) => number.ToString(CultureInfo.InvariantCulture);

    private static string FormatTable<T>(Column<T>[] columns, IEnumerable<T> lines)
    {
        string[] table =
        [
            FormatLine(columns.Select(column => column.Header)),
            FormatLine(columns.Select(_ => "---")),
            .. lines.Select(line => FormatLine(columns.Select(column => column.Cell(line)))),
        ];
        return string.Join('\n', table);
    }

    private static string FormatLine(IEnumerable<string> cells) => $"| {string.Join(" | ", cells)} |";

    private sealed record Column<T>(string Header, Func<T, string> Cell);

    private sealed record RowKey(int Tier, string Setup, BuildPlace Place, string Shared);

    private sealed record ReviewKey(string Setup, BuildPlace Place, string Shared);

    private sealed record Row(RowKey Key, IReadOnlyList<RunResult> Runs, IReadOnlyList<RunScore> Scores);

    private sealed record ReviewRow(ReviewKey Key, IReadOnlyList<JudgedReview> Reviews)
    {
        public ReviewFigures Figures => new ReviewFigures(Reviews);
    }

    private sealed record CaseRow(string Case, ReviewRow Row);
}

public sealed record ReportInputs(
    IReadOnlyList<RunResult> Results,
    IReadOnlyDictionary<string, string> CurrentTicketKeys,
    IReadOnlyList<RunScore> Scores,
    IReadOnlyList<ReviewResult> Reviews,
    IReadOnlyList<FindingMatch> Matches,
    CurrentCases CurrentCaseKeys)
{
    public static ReportInputs Read(RepositoryFiles files, string resultsFolder)
    {
        IReadOnlyList<RunResult> results = new ResultStore(resultsFolder).ReadAll();
        HashSet<string> ran = results.Select(result => result.Ticket).ToHashSet(StringComparer.Ordinal);
        Dictionary<string, string> ticketKeys = Ticket.ReadAll(files.BenchFolder)
            .Where(ticket => ran.Contains(ticket.Name))
            .ToDictionary(ticket => ticket.Name, ticket => RunKey.HashTicket(files, ticket), StringComparer.Ordinal);
        IReadOnlyList<ReviewResult> reviews = new ReviewStore(resultsFolder).ReadAll();
        return new ReportInputs(
            results,
            ticketKeys,
            new RunScores(files, resultsFolder).Find(results, ticketKeys),
            reviews,
            new MatchStore(resultsFolder).ReadAll(),
            CurrentCases.Read(files, reviews));
    }
}
