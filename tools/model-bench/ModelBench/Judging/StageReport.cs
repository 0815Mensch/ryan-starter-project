using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Judging;

public static class StageReport
{
    public const string FileName = "first-stage.md";

    public const string SkillsFileName = "second-stage.md";

    private const int FewestWrappers = 2;

    private const string WholeTokens = "N0";

    private const string NoneNamed = "none";

    private const string NoValue = "-";

    private const string RecordedLabel = "Two best for the second stage";

    private const string IgnoringLabel =
        "Two best without the subagent condition, for comparison and not recorded";

    private const int WrapperColumn = 0;

    private const int PassedColumn = 2;

    private static readonly string[] Headers =
    [
        "Wrapper",
        "Model",
        "Passed",
        "No current result",
        "Failures",
        "Turns",
        "Input tokens",
        "Output tokens",
        "Cache read tokens",
        "Wrapper versions",
    ];

    private static readonly StageWording WithoutSkills = new StageWording(
        Title: "# First stage",
        Setups: "One run of each wrapper and model on each of these tickets, without skills or reviewer",
        Notes: [],
        WinnerLabel: "Winner");

    private static readonly StageWording WithSkills = new StageWording(
        Title: "# Second stage",
        Setups: "One run of each of the two best wrappers and each model on each of these tickets, with skills, "
            + "without reviewer",
        Notes:
        [
            "A subagent's requests and tokens count to its session. Only Claude Code has the repository's agent "
                + "types: another wrapper gives its own general subagent.",
        ],
        WinnerLabel: "Winner with skills");

    public static StageReportResult Write(
        IReadOnlyList<RunResult> results,
        StageCall call,
        IReadOnlyDictionary<StageRun, RunKey> currentKeys)
    {
        StageRow[] rows = ListRows(results.Where(result => IsCurrent(result, currentKeys)), call);
        IReadOnlyList<WrapperRuns> ordered = Order(call.Wrappers.Select(wrapper =>
            new WrapperRuns(wrapper, [.. rows.Where(row => row.Wrapper == wrapper).SelectMany(row => row.Runs)])));
        bool hasEveryRun = Array.TrueForAll(rows, row => row.Runs.Count == FirstStage.TicketNames.Count);
        Winner winner = ChooseWinner(ordered, hasEveryRun);
        StageWording wording = call.UsesSkills ? WithSkills : WithoutSkills;
        (TwoBest best, TwoBest ignoringSubagents) = ChooseTwoBest(call, winner, ordered);
        string[] blocks =
        [
            wording.Title,
            $"{wording.Setups} and with thinking off: {string.Join(", ", FirstStage.TicketNames)}.",
            WriteTable(rows, call),
            "Turns are requests to the model server, and tokens are counted there, alike for every wrapper.",
            .. wording.Notes,
            .. SayDifferingVersions(ordered),
            .. LocalRunNotes.SayDifferingOllamaVersions(ordered),
            .. SayOrder(ordered, winner, call),
            Describe(wording, winner),
            .. SayTwoBest(call, ordered, best, ignoringSubagents),
            .. LocalRunNotes.ListFirstRequests(ordered),
        ];
        return new StageReportResult(
            string.Join("\n\n", blocks) + "\n",
            winner,
            best,
            ignoringSubagents,
            hasEveryRun);
    }

    public static IReadOnlyList<WrapperRuns> Order(IEnumerable<WrapperRuns> wrappers) =>
    [
        .. wrappers
            .OrderByDescending(runs => runs.Passed)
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
                    FirstStage.TicketNames.Select(ticket => new StageRun(Setup: setup, Ticket: ticket));
                return new StageRow(wrapper, model, [.. wanted.Where(byRun.ContainsKey).Select(run => byRun[run])]);
            })),
        ];
    }

    private static (TwoBest Best, TwoBest IgnoringSubagents) ChooseTwoBest(
        StageCall call,
        Winner winner,
        IReadOnlyList<WrapperRuns> ordered)
    {
        if (call.UsesSkills)
        {
            TwoBest onlyFirst = new NoPair("only the first stage chooses them.");
            return (onlyFirst, onlyFirst);
        }

        return winner is NoWinner none
            ? (new NoPair(none.Why), new NoPair(none.Why))
            : (TwoBest.Choose(ordered, call.WithoutSubagents), TwoBest.ChooseIgnoringSubagents(ordered));
    }

    private static IEnumerable<string> SayTwoBest(
        StageCall call,
        IReadOnlyList<WrapperRuns> ordered,
        TwoBest best,
        TwoBest ignoringSubagents)
    {
        if (call.UsesSkills)
        {
            return [];
        }

        return
        [
            Describe(RecordedLabel, best),
            .. SaySkipped(ordered, call),
            Describe(IgnoringLabel, ignoringSubagents),
        ];
    }

    private static Winner ChooseWinner(IReadOnlyList<WrapperRuns> ordered, bool hasEveryRun)
    {
        string refusal = (ordered.Count < FewestWrappers, hasEveryRun, ordered.Any(runs => runs.Passed > 0)) switch
        {
            (true, _, _) => "fewer than two wrappers are named.",
            (_, false, _) => "a named wrapper lacks a current result for a named model and ticket.",
            (_, _, false) => "no run passed.",
            _ => "",
        };
        return refusal.Length == 0 ? new Chosen(ordered[0].Wrapper) : new NoWinner(refusal);
    }

    private static string WriteTable(StageRow[] rows, StageCall call)
    {
        IEnumerable<string[]> notRun = Enum.GetValues<Wrapper>().Except(call.Wrappers).Select(FormatNotRun);
        string[][] lines =
        [
            Headers,
            [.. Headers.Select(_ => "---")],
            .. rows.Select(FormatCells),
            .. notRun,
        ];
        return string.Join('\n', lines.Select(cells => $"| {string.Join(" | ", cells)} |"));
    }

    private static string[] FormatNotRun(Wrapper wrapper)
    {
        string[] cells = [.. Headers.Select(_ => NoValue)];
        cells[WrapperColumn] = WrapperNames.NameOf(wrapper);
        cells[PassedColumn] = "not run";
        return cells;
    }

    private static string[] FormatCells(StageRow row)
    {
        TokenCount tokens = row.Runs
            .SelectMany(run => run.Usage)
            .Aggregate(TokenCount.Zero, (total, usage) => total.Add(usage.Tokens));
        return
        [
            WrapperNames.NameOf(row.Wrapper),
            row.Model.ToString(),
            $"{Format(row.Runs.Count(run => run.IsPassed))} of {Format(FirstStage.TicketNames.Count)}",
            Format(FirstStage.TicketNames.Count - row.Runs.Count),
            ListFailures(row.Runs),
            Format(row.Runs.Sum(run => run.ServerRequests)),
            FormatTokens(tokens.Input),
            FormatTokens(tokens.Output),
            FormatTokens(tokens.CacheRead),
            Join(ListVersions(row.Runs)),
        ];
    }

    private static string ListFailures(IReadOnlyList<RunResult> runs) =>
        Join(runs
            .Where(run => run.Reason != FailReason.None)
            .GroupBy(run => run.Reason)
            .OrderBy(group => group.Key)
            .Select(group => $"{group.Key} {Format(group.Count())}"));

    private static string[] ListVersions(IReadOnlyList<RunResult> runs) =>
    [
        .. runs
            .SelectMany(run => run.Versions)
            .Select(version => version.Version)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    private static IEnumerable<string> SayDifferingVersions(IReadOnlyList<WrapperRuns> wrappers) =>
        wrappers
            .OrderBy(runs => runs.Wrapper)
            .Select(runs => (runs.Wrapper, Versions: ListVersions(runs.Runs)))
            .Where(used => used.Versions.Length > 1)
            .Select(used => $"Different versions of {WrapperNames.NameOf(used.Wrapper)} were counted together: "
                + $"{Join(used.Versions)}.");

    private static IEnumerable<string> SayOrder(IReadOnlyList<WrapperRuns> ordered, Winner winner, StageCall call)
    {
        if (winner is not Chosen)
        {
            return [];
        }

        IEnumerable<string> lines = ordered.Select((runs, index) =>
            $"{Format(index + 1)}. {WrapperNames.NameOf(runs.Wrapper)}: {Format(runs.Passed)} of "
            + $"{Format(runs.Runs.Count)} passed, {FormatTokens(runs.Tokens)} input and output tokens"
            + (call.WithoutSubagents.Contains(runs.Wrapper) ? ", no subagents" : ""));
        return ["## Order", string.Join('\n', lines)];
    }

    private static string Describe(StageWording wording, Winner winner) => winner switch
    {
        Chosen chosen => $"{wording.WinnerLabel}: {WrapperNames.NameOf(chosen.Value)}",
        NoWinner none => $"{wording.WinnerLabel}: none, because {none.Why} The stored records stay as they were.",
        _ => throw new System.Diagnostics.UnreachableException(),
    };

    private static string Describe(string label, TwoBest best) => best switch
    {
        Pair pair => $"{label}: {WrapperNames.NameOf(pair.First)}, {WrapperNames.NameOf(pair.Second)}",
        NoPair none => $"{label}: none, because {none.Why}",
        _ => throw new System.Diagnostics.UnreachableException(),
    };

    private static IEnumerable<string> SaySkipped(IReadOnlyList<WrapperRuns> ordered, StageCall call)
    {
        string[] skipped =
        [
            .. ordered
                .Where(runs => runs.Passed > 0 && call.WithoutSubagents.Contains(runs.Wrapper))
                .Select(runs => WrapperNames.NameOf(runs.Wrapper)),
        ];
        return skipped.Length == 0
            ? []
            : [$"Known to lack subagents, so not among the two best: {Join(skipped)}."];
    }

    private static string Join(IEnumerable<string> names)
    {
        string joined = string.Join(", ", names);
        return joined.Length == 0 ? NoneNamed : joined;
    }

    private static string Format(int number) => number.ToString(CultureInfo.InvariantCulture);

    private static string FormatTokens(long tokens) => tokens.ToString(WholeTokens, CultureInfo.InvariantCulture);

    private sealed record StageRow(Wrapper Wrapper, ModelChoice Model, IReadOnlyList<RunResult> Runs);

    private sealed record StageWording(string Title, string Setups, IReadOnlyList<string> Notes, string WinnerLabel);
}

public sealed record StageRun(string Setup, string Ticket);

public sealed record WrapperRuns(Wrapper Wrapper, IReadOnlyList<RunResult> Runs)
{
    public int Passed => Runs.Count(run => run.IsPassed);

    public long Tokens => Runs.SelectMany(run => run.Usage).Sum(usage => usage.Tokens.Input + usage.Tokens.Output);
}

public abstract record Winner
{
    private protected Winner()
    {
    }
}

public sealed record Chosen(Wrapper Value) : Winner;

public sealed record NoWinner(string Why) : Winner;

public sealed record StageReportResult(
    string Markdown,
    Winner Winner,
    TwoBest Best,
    TwoBest BestIgnoringSubagents,
    bool HasEveryRun);
