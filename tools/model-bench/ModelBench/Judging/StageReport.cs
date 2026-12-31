using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

public static class StageReport
{
    public const string FileName = "screen.md";

    private const string WrapperHeader = "Wrapper";

    private const string FallbackIntro =
        "Each of these failed nearly everything with skills. These runs count in no order.";

    public static StageReportResult Write(
        IReadOnlyList<RunResult> results,
        StageCall call,
        IReadOnlyDictionary<StageRun, RunKey> currentKeys)
    {
        RunResult[] current = [.. results.Where(result => IsCurrent(result, currentKeys))];
        StageRow[] rows = ListRows(current, call, ReviewMethod.Handoff);
        StageRow[] withoutSkills =
            [.. ListRows(current, call, ReviewMethod.WithoutSkills).Where(row => IsFallenBack(row, rows))];
        StageRow[] every = [.. rows, .. withoutSkills];
        WrapperRuns[] wrappers =
        [
            .. call.Wrappers.Select(wrapper =>
                new WrapperRuns(wrapper, [.. every.Where(row => row.Wrapper == wrapper).SelectMany(row => row.Runs)])),
        ];
        string[] blocks =
        [
            "# Screen",
            "One run of each wrapper and model on each of these tickets, with skills, without reviewer and with "
                + $"thinking off: {string.Join(", ", ScreenTickets.Names)}.",
            WriteTable(rows, call),
            .. SayWithoutSkills(withoutSkills),
            .. SayRefused(rows),
            "Turns are requests to the model server, and tokens are counted there, alike for every wrapper.",
            "Reviews are by handoff: no session has subagents, and the requests and tokens of the reviewers' "
                + "sessions count to the run.",
            .. SayDifferingVersions(wrappers),
            .. LocalRunNotes.SayDifferingOllamaVersions(wrappers),
            .. LocalRunNotes.ListFirstRequests(wrappers),
            TicketNotes.List(),
        ];
        return new StageReportResult(
            string.Join("\n\n", blocks) + "\n",
            HasEveryRun: Array.TrueForAll(every, row => row.Runs.Count == ScreenTickets.Names.Count));
    }

    public static IReadOnlyList<WrapperRuns> Order(IEnumerable<WrapperRuns> wrappers) =>
    [
        .. wrappers
            .OrderByDescending(runs => runs.Counted)
            .ThenBy(runs => runs.Wrapper == Wrapper.ClaudeCode)
            .ThenBy(runs => runs.Tokens)
            .ThenBy(runs => runs.Wrapper),
    ];

    public static bool IsCurrent(RunResult result, IReadOnlyDictionary<StageRun, RunKey> currentKeys) =>
        result is { Repeat: 1, Place: BuildPlace.Sandbox }
        && currentKeys.TryGetValue(new StageRun(Setup: result.Setup, Ticket: result.Ticket), out RunKey? key)
        && key == result.Key;

    private static StageRow[] ListRows(IReadOnlyList<RunResult> current, StageCall call, ReviewMethod method)
    {
        Dictionary<StageRun, RunResult> byRun =
            current.ToDictionary(result => new StageRun(Setup: result.Setup, Ticket: result.Ticket));
        return
        [
            .. call.Wrappers.SelectMany(wrapper => call.Models.Select(model =>
            {
                string setup = StageCall.CreateSetup(model, wrapper, method).FolderName;
                IEnumerable<StageRun> wanted =
                    ScreenTickets.Names.Select(ticket => new StageRun(Setup: setup, Ticket: ticket));
                return new StageRow(wrapper, model, [.. wanted.Where(byRun.ContainsKey).Select(run => byRun[run])]);
            })),
        ];
    }

    private static bool IsFallenBack(StageRow row, StageRow[] skilled) =>
        new FinalsPair(row.Wrapper, row.Model).CanRunWithoutSkills
        && Array.Exists(skilled, other => other.Wrapper == row.Wrapper
            && other.Model == row.Model
            && IsDue(other));

    private static bool IsDue(StageRow skilled) => Fallback.IsDue(skilled.Runs, ScreenTickets.Names.Count);

    private static IEnumerable<string> SayRefused(StageRow[] skilled) => FallbackNotes.ListRefused(skilled
        .Where(IsDue)
        .Select(row => StageCall.CreateSetup(row.Model, row.Wrapper, ReviewMethod.Handoff)));

    private static IEnumerable<string> SayWithoutSkills(StageRow[] rows)
    {
        if (rows.Length == 0)
        {
            return [];
        }

        string[] headers =
        [
            WrapperHeader,
            "Model",
            "Passed",
            .. ListFigureHeaders(),
            "Wrapper versions",
        ];
        IEnumerable<string[]> cells = rows.Select(row => (string[])
        [
            WrapperNames.NameOf(row.Wrapper),
            row.Model.ToString(),
            $"{Format(row.Runs.Count(run => run.IsPassed))} of {Format(ScreenTickets.Names.Count)}",
            .. FormatFigures(row),
            ListVersions(row.Runs),
        ]);
        string table = FormatTable([headers, [.. headers.Select(_ => "---")], .. cells]);
        return ["## Without skills", FallbackIntro, table];
    }

    private static string WriteTable(StageRow[] rows, StageCall call)
    {
        string[] headers = ListHeaders();
        IEnumerable<string[]> notRun =
            Enum.GetValues<Wrapper>().Except(call.Wrappers).Select(wrapper => FormatNotRun(wrapper, headers));
        return FormatTable(
        [
            headers,
            [.. headers.Select(_ => "---")],
            .. rows.Select(FormatCells),
            .. notRun,
        ]);
    }

    private static string[] ListHeaders() =>
    [
        WrapperHeader,
        "Model",
        "Passed and followed",
        "Passed, not followed",
        .. ListFigureHeaders(),
        "Reviews",
        "Wrapper versions",
    ];

    private static string[] ListFigureHeaders() =>
        ["No current result", "Failures", "Turns", "Input tokens", "Output tokens", "Cache read tokens"];

    private static string[] FormatNotRun(Wrapper wrapper, string[] headers)
    {
        string[] cells = [.. headers.Select(_ => NoValue)];
        cells[Array.IndexOf(headers, WrapperHeader)] = WrapperNames.NameOf(wrapper);
        cells[Array.FindIndex(headers, header => header.StartsWith("Passed", StringComparison.Ordinal))] = "not run";
        return cells;
    }

    private static string[] FormatCells(StageRow row) =>
    [
        WrapperNames.NameOf(row.Wrapper),
        row.Model.ToString(),
        .. FormatPassed(row),
        .. FormatFigures(row),
        ListReviews(row.Runs),
        ListVersions(row.Runs),
    ];

    private static string[] FormatFigures(StageRow row)
    {
        TokenCount tokens = SumTokens(row.Runs);
        return
        [
            Format(ScreenTickets.Names.Count - row.Runs.Count),
            ListFailures(row.Runs),
            CountTurns(row.Runs),
            FormatTokens(tokens.Input),
            FormatTokens(tokens.Output),
            FormatTokens(tokens.CacheRead),
        ];
    }

    private static string[] FormatPassed(StageRow row)
    {
        int counted = row.Runs.Count(WrapperRuns.Counts);
        return
        [
            $"{Format(counted)} of {Format(ScreenTickets.Names.Count)}",
            Format(row.Runs.Count(run => run.IsPassed) - counted),
        ];
    }

    private sealed record StageRow(Wrapper Wrapper, ModelChoice Model, IReadOnlyList<RunResult> Runs);
}

public sealed record StageRun(string Setup, string Ticket);

public sealed record WrapperRuns(Wrapper Wrapper, IReadOnlyList<RunResult> Runs)
{
    public int Passed => Runs.Count(run => run.IsPassed);

    public int Counted => Runs.Count(Counts);

    public long Tokens =>
        Runs.Where(Counts).SelectMany(run => run.Usage).Sum(usage => usage.Tokens.Input + usage.Tokens.Output);

    public static bool Counts(RunResult run) =>
        run.IsPassed && (run.WorkflowFollowed || !Setup.FromFolderName(run.Setup).UsesSkills);
}

public abstract record Winner
{
    private protected Winner()
    {
    }
}

public sealed record Chosen(Wrapper Value) : Winner;

public sealed record NoWinner(string Why) : Winner;

public sealed record StageReportResult(string Markdown, bool HasEveryRun);
