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

    private const string WholeTokens = "N0";

    private const string Dollars = "0.0000";

    private const string CostNote =
        "Cost is Claude Code's figure at API prices: a measure of usage, not money paid.";

    private static readonly Column<Row>[] RunColumns =
    [
        .. IdentifyBy<Row>(row => row.Key),
        new Column<Row>("Passed", row => $"{Format(row.Runs.Count(run => run.IsPassed))} of {Format(row.Runs.Count)}"),
        new Column<Row>("Runs made", row => Format(row.Runs.Count)),
        new Column<Row>("Regraded", row => row.Runs.Any(run => run.RegradedFrom.Length > 0) ? "yes" : "no"),
        new Column<Row>("Flagged", row => Format(row.Runs.Count(run => run.Flags.Count > 0))),
        new Column<Row>("Flagged, both grades passed", row => Format(row.Runs.Count(IsFlaggedOnly))),
        new Column<Row>("Check failures", row => Format(row.Runs.Count(HasFailedCheck))),
        new Column<Row>("Failures", row => ListFailures(row.Runs)),
        new Column<Row>("Wrapper versions", row => ListVersions(row.Runs)),
        new Column<Row>("Subagent models", row => ListSubagentModels(row.Runs)),
        new Column<Row>("Score", FormatScore),
        new Column<Row>("Reference score", row => FormatAverage(row.Scores.Select(score => score.Reference.Points))),
        new Column<Row>("Judge", row => Join(row.Scores.Select(score => score.Change.JudgeModel).Distinct())),
    ];

    private static readonly Column<TokenLine>[] TokenColumns =
    [
        .. IdentifyBy<TokenLine>(line => line.Row.Key),
        new Column<TokenLine>("Role", line => Name(line.Role)),
        new Column<TokenLine>("Model", line => line.Model),
        new Column<TokenLine>("Input", line => line.FormatMean(line.Total.Input)),
        new Column<TokenLine>("Output", line => line.FormatMean(line.Total.Output)),
        new Column<TokenLine>("Cache write", line => line.FormatMean(line.Total.CacheWrite)),
        new Column<TokenLine>("Cache read", line => line.FormatMean(line.Total.CacheRead)),
        new Column<TokenLine>("Cost in USD", FormatCost),
    ];

    public static string Write(ReportInputs inputs)
    {
        ILookup<bool, RunResult> isCurrent = inputs.Results.ToLookup(run =>
            inputs.CurrentTicketKeys.TryGetValue(run.Ticket, out string? key) && key == run.Key.Ticket);
        string[] blocks =
        [
            "# Model benchmark report",
            .. SayLeftOut(isCurrent[false]),
            .. WriteTables(GroupRows(isCurrent[true], inputs.Scores.ToDictionary(score => score.Run))),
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

    private static IEnumerable<TokenLine> SumTokens(Row row) =>
        row.Runs
            .SelectMany(run => run.Usage)
            .GroupBy(usage => (usage.Role, usage.Model))
            .OrderBy(group => group.Key.Role)
            .ThenBy(group => group.Key.Model, StringComparer.Ordinal)
            .Select(group => new TokenLine(
                row,
                group.Key.Role,
                group.Key.Model,
                group.Aggregate(TokenCount.Zero, (total, usage) => total.Add(usage.Tokens))));

    private static Column<T>[] IdentifyBy<T>(Func<T, RowKey> key) =>
    [
        new Column<T>("Setup", line => key(line).Setup),
        new Column<T>("Tier", line => Format(key(line).Tier)),
        new Column<T>("Built", line => Name(key(line).Place)),
        new Column<T>("Key", line => string.Concat(key(line).Shared.Take(ShownKeyLength))),
    ];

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

    private static bool IsFlaggedOnly(RunResult run) =>
        run is { Flags.Count: > 0, HasPassedHidden: true, HasPassedCheck: true };

    private static bool HasFailedCheck(RunResult run) => !run.HasPassedCheck && !RunResult.IsSessionLimit(run.Reason);

    private static string ListFailures(IReadOnlyList<RunResult> runs) =>
        Join(runs
            .Where(run => run.Reason != FailReason.None)
            .GroupBy(run => run.Reason)
            .OrderBy(group => group.Key)
            .Select(group => $"{group.Key} {Format(group.Count())}"));

    private static string ListVersions(IReadOnlyList<RunResult> runs) =>
        Join(runs
            .SelectMany(run => run.Versions)
            .Select(version => $"{Name(version.Role)} {version.Version}")
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal));

    private static string ListSubagentModels(IReadOnlyList<RunResult> runs) =>
        Join(runs.SelectMany(FindSubagentModels).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    private static IEnumerable<string> FindSubagentModels(RunResult run)
    {
        Setup setup = Setup.FromFolderName(run.Setup);
        return run.Usage
            .Where(usage => !usage.Model.Contains(setup.ModelOf(usage.Role).Name, StringComparison.Ordinal))
            .Select(usage => usage.Model);
    }

    private static string FormatCost(TokenLine line)
    {
        string mean = line.FormatMean(line.Total.CostUsd, Dollars);
        return (ModelChoice.IsLocalName(line.Model), line.HoldsCutOffRun) switch
        {
            (true, _) => NoneNamed,
            (false, true) => $"{mean} (too low)",
            (false, false) => mean,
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

    private sealed record Row(RowKey Key, IReadOnlyList<RunResult> Runs, IReadOnlyList<RunScore> Scores);

    private sealed record TokenLine(Row Row, Role Role, string Model, TokenCount Total)
    {
        public bool HoldsCutOffRun =>
            Row.Runs.SelectMany(run => run.Usage).Any(usage => usage.Role == Role && !usage.Tokens.IsCostComplete);

        public string FormatMean(long total) => FormatMean(total, WholeTokens);

        public string FormatMean(decimal total, string format) =>
            (total / Row.Runs.Count).ToString(format, CultureInfo.InvariantCulture);
    }
}

public sealed record ReportInputs(
    IReadOnlyList<RunResult> Results,
    IReadOnlyDictionary<string, string> CurrentTicketKeys,
    IReadOnlyList<RunScore> Scores)
{
    public static ReportInputs Read(RepositoryFiles files, string resultsFolder)
    {
        IReadOnlyList<RunResult> results = new ResultStore(resultsFolder).ReadAll();
        HashSet<string> ran = results.Select(result => result.Ticket).ToHashSet(StringComparer.Ordinal);
        Dictionary<string, string> ticketKeys = Ticket.ReadAll(files.BenchFolder)
            .Where(ticket => ran.Contains(ticket.Name))
            .ToDictionary(ticket => ticket.Name, ticket => RunKey.HashTicket(files, ticket), StringComparer.Ordinal);
        return new ReportInputs(results, ticketKeys, new RunScores(files, resultsFolder).Find(results, ticketKeys));
    }
}
