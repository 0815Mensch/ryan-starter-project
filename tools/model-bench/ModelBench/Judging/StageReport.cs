using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

public static class StageReport
{
    public const string FileName = "first-stage.md";

    public const string SkillsFileName = "second-stage.md";

    private const string WrapperHeader = "Wrapper";

    private static readonly string[] PassedWithoutSkills = ["Passed"];

    private static readonly string[] PassedWithSkills = ["Passed and followed", "Passed, not followed"];

    private static readonly StageWording WithoutSkills = new StageWording(
        Title: "# First stage",
        Setups: "One run of each wrapper and model on each of these tickets, without skills or reviewer",
        Notes: []);

    private static readonly StageWording WithSkills = new StageWording(
        Title: "# Second stage",
        Setups: "One run of each wrapper and model on each of these tickets, with skills, without reviewer",
        Notes:
        [
            "Reviews are by handoff: no session has subagents, and the requests and tokens of the reviewers' "
                + "sessions count to the run.",
        ]);

    public static StageReportResult Write(
        IReadOnlyList<RunResult> results,
        StageCall call,
        IReadOnlyDictionary<StageRun, RunKey> currentKeys)
    {
        StageRow[] rows = ListRows(results.Where(result => IsCurrent(result, currentKeys)), call);
        WrapperRuns[] wrappers =
        [
            .. call.Wrappers.Select(wrapper =>
                new WrapperRuns(wrapper, [.. rows.Where(row => row.Wrapper == wrapper).SelectMany(row => row.Runs)])),
        ];
        StageWording wording = call.UsesSkills ? WithSkills : WithoutSkills;
        string[] blocks =
        [
            wording.Title,
            $"{wording.Setups} and with thinking off: {string.Join(", ", ScreenTickets.Names)}.",
            WriteTable(rows, call),
            .. TicketSizeNote.For(ScreenTickets.Names),
            "Turns are requests to the model server, and tokens are counted there, alike for every wrapper.",
            .. wording.Notes,
            .. SayDifferingVersions(wrappers),
            .. LocalRunNotes.SayDifferingOllamaVersions(wrappers),
            .. LocalRunNotes.ListFirstRequests(wrappers),
        ];
        return new StageReportResult(
            string.Join("\n\n", blocks) + "\n",
            HasEveryRun: Array.TrueForAll(rows, row => row.Runs.Count == ScreenTickets.Names.Count));
    }

    public static IReadOnlyList<WrapperRuns> Order(IEnumerable<WrapperRuns> wrappers) =>
    [
        .. wrappers
            .OrderByDescending(runs => runs.Counted)
            .ThenBy(runs => runs.Wrapper == Wrapper.ClaudeCode)
            .ThenBy(runs => runs.Tokens)
            .ThenBy(runs => runs.Wrapper),
    ];

    private static bool IsCurrent(RunResult result, IReadOnlyDictionary<StageRun, RunKey> currentKeys) =>
        result is { Repeat: 1, Place: BuildPlace.Sandbox }
        && currentKeys.TryGetValue(new StageRun(Setup: result.Setup, Ticket: result.Ticket), out RunKey? key)
        && key == result.Key;

    private static StageRow[] ListRows(IEnumerable<RunResult> current, StageCall call)
    {
        Dictionary<StageRun, RunResult> byRun =
            current.ToDictionary(result => new StageRun(Setup: result.Setup, Ticket: result.Ticket));
        return
        [
            .. call.Wrappers.SelectMany(wrapper => call.Models.Select(model =>
            {
                string setup = call.CreateSetup(model, wrapper).FolderName;
                IEnumerable<StageRun> wanted =
                    ScreenTickets.Names.Select(ticket => new StageRun(Setup: setup, Ticket: ticket));
                return new StageRow(wrapper, model, [.. wanted.Where(byRun.ContainsKey).Select(run => byRun[run])]);
            })),
        ];
    }

    private static string WriteTable(StageRow[] rows, StageCall call)
    {
        string[] headers = ListHeaders(call);
        IEnumerable<string[]> notRun =
            Enum.GetValues<Wrapper>().Except(call.Wrappers).Select(wrapper => FormatNotRun(wrapper, headers));
        return FormatTable(
        [
            headers,
            [.. headers.Select(_ => "---")],
            .. rows.Select(row => FormatCells(row, call)),
            .. notRun,
        ]);
    }

    private static string[] ListHeaders(StageCall call) =>
    [
        WrapperHeader,
        "Model",
        .. call.UsesSkills ? PassedWithSkills : PassedWithoutSkills,
        "No current result",
        "Failures",
        "Turns",
        "Input tokens",
        "Output tokens",
        "Cache read tokens",
        .. call.UsesSkills ? new[] { "Reviews" } : [],
        "Wrapper versions",
    ];

    private static string[] FormatNotRun(Wrapper wrapper, string[] headers)
    {
        string[] cells = [.. headers.Select(_ => NoValue)];
        cells[Array.IndexOf(headers, WrapperHeader)] = WrapperNames.NameOf(wrapper);
        cells[Array.FindIndex(headers, header => header.StartsWith("Passed", StringComparison.Ordinal))] = "not run";
        return cells;
    }

    private static string[] FormatCells(StageRow row, StageCall call)
    {
        TokenCount tokens = SumTokens(row.Runs);
        return
        [
            WrapperNames.NameOf(row.Wrapper),
            row.Model.ToString(),
            .. FormatPassed(row, call),
            Format(ScreenTickets.Names.Count - row.Runs.Count),
            ListFailures(row.Runs),
            CountTurns(row.Runs),
            FormatTokens(tokens.Input),
            FormatTokens(tokens.Output),
            FormatTokens(tokens.CacheRead),
            .. call.UsesSkills ? new[] { ListReviews(row.Runs) } : [],
            ListVersions(row.Runs),
        ];
    }

    private static string[] FormatPassed(StageRow row, StageCall call)
    {
        int counted = row.Runs.Count(WrapperRuns.Counts);
        string ofAll = $"{Format(counted)} of {Format(ScreenTickets.Names.Count)}";
        return call.UsesSkills
            ? [ofAll, Format(row.Runs.Count(run => run.IsPassed) - counted)]
            : [ofAll];
    }

    private sealed record StageRow(Wrapper Wrapper, ModelChoice Model, IReadOnlyList<RunResult> Runs);

    private sealed record StageWording(string Title, string Setups, IReadOnlyList<string> Notes);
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
