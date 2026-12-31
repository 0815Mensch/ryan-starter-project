using System.Diagnostics;
using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

public static class FinalsReport
{
    public const string FileName = "finals.md";

    private const string MeanFormat = "0.00";

    private static readonly string[] Headers = ["Figure", "Handoff", "Continuous"];

    private static readonly string[] FallbackHeaders = ["Figure", "Without skills"];

    public static FinalsReportResult Write(FinalsStanding standing)
    {
        Winner winner = FinalsWinner.Choose(standing);
        WrapperRuns[] finalists = [.. standing.Finalists.Select(wrapper => new WrapperRuns(wrapper, [.. standing.Runs
            .Where(run => Setup.FromFolderName(run.Setup).LocalWrapper == wrapper)]))];
        string[] blocks =
        [
            "# Finals",
            "Each finalist runs each model on each of these tickets 3 times with skills by handoff and, where it has "
                + "subagents, 3 times with skills by continuous worker. The screen run is the first of the 3. "
                + $"Thinking is off: {string.Join(", ", ScreenTickets.Names)}.",
            TicketNotes.List(),
            .. SayOrder(standing),
            .. SaySkipped(standing),
            DescribeWinner(winner),
            .. standing.Finalists.SelectMany(wrapper =>
                standing.Models.SelectMany(model => SayFigures(standing, wrapper, model))),
            .. FallbackNotes.ListRefused(FinalsFallback.ListDueSetups(standing)),
            "Turns are requests to the model server, and tokens are counted there, alike for every wrapper.",
            .. SayDifferingVersions(finalists),
            .. LocalRunNotes.SayDifferingOllamaVersions(finalists),
            .. SayComparison(standing),
            .. LocalRunNotes.ListFirstRequests(finalists),
        ];
        return new FinalsReportResult(string.Join("\n\n", blocks) + "\n", winner);
    }

    private static IEnumerable<string> SayOrder(FinalsStanding standing)
    {
        IEnumerable<string> lines = standing.ScreenOrder.Select((runs, index) =>
            $"{Format(index + 1)}. {WrapperNames.NameOf(runs.Wrapper)}: {Format(runs.Counted)} of "
            + $"{Format(runs.Runs.Count)} counted, {FormatTokens(runs.Tokens)} input and output tokens"
            + (standing.WithoutSubagents.Contains(runs.Wrapper) ? ", no subagents" : ""));
        return
        [
            "## Screen order",
            string.Join('\n', lines),
            $"Finalists: {JoinNames(standing.Finalists)}.",
            "For comparison, the first two of this order with a counted run that can have subagents: "
                + DescribeComparison(TwoBest.Choose(standing.ScreenOrder, standing.WithoutSubagents))
                + " Nothing is run or recorded for them, and subagents are not tried for a wrapper that is no "
                + "finalist.",
        ];
    }

    private static string DescribeComparison(TwoBest best) => best switch
    {
        Pair pair => JoinNames([pair.First, pair.Second]) + ".",
        NoPair none => $"none, because {none.Why}",
        _ => throw new UnreachableException(),
    };

    private static string JoinNames(IEnumerable<Wrapper> wrappers) => Join(wrappers.Select(WrapperNames.NameOf));

    private static IEnumerable<string> SaySkipped(FinalsStanding standing)
    {
        IEnumerable<string> lines = standing.Skipped.Select(model => $"- {model}: no finalist passed a screen run.");
        return standing.Skipped.Count == 0 ? [] : ["## Skipped", string.Join('\n', lines)];
    }

    private static string DescribeWinner(Winner winner) => winner switch
    {
        Chosen chosen => $"Winner: {WrapperNames.NameOf(chosen.Value)}",
        NoWinner none => $"Winner: none, because {none.Why} The stored record stays as it was.",
        _ => throw new UnreachableException(),
    };

    private static IEnumerable<string> SayFigures(FinalsStanding standing, Wrapper wrapper, ModelChoice model) =>
    [
        $"## {WrapperNames.NameOf(wrapper)} with {model}",
        WriteTable(standing, wrapper, model, FinalsStanding.Methods, Headers),
        .. SayWithoutSkills(standing, wrapper, model),
    ];

    private static IEnumerable<string> SayWithoutSkills(
        FinalsStanding standing,
        Wrapper wrapper,
        ModelChoice model) =>
        standing.ListRepeats(wrapper, model, ReviewMethod.WithoutSkills).Count == 0
            ? []
            :
            [
                "Without skills, apart from the figures above:",
                WriteTable(standing, wrapper, model, [ReviewMethod.WithoutSkills], FallbackHeaders),
            ];

    private static string WriteTable(
        FinalsStanding standing,
        Wrapper wrapper,
        ModelChoice model,
        IReadOnlyList<ReviewMethod> methods,
        string[] headers)
    {
        MethodColumn[] columns =
        [
            .. methods.Select(method => new MethodColumn(
                method,
                standing.Select(wrapper, model, method),
                standing.CountWanted(wrapper, model, method),
                standing.Scores)),
        ];
        IEnumerable<IReadOnlyList<string>> rows = ListFigures()
            .Select(figure => (IReadOnlyList<string>)[figure.Name, .. columns.Select(figure.Format)]);
        return FormatTable([headers, [.. headers.Select(_ => "---")], .. rows]);
    }

    private static Figure[] ListFigures() =>
    [
        new Figure("Passed", column => $"{Format(column.Passed)} of {Format(column.Wanted)}"),
        new Figure("Passed and followed", column => column.UsesSkills
            ? $"{Format(column.Runs.Count(WrapperRuns.Counts))} of {Format(column.Wanted)}"
            : NoValue),
        new Figure("Passed, not followed", column => column.UsesSkills
            ? Format(column.Passed - column.Runs.Count(WrapperRuns.Counts))
            : NoValue),
        new Figure("Mean blind score of passed runs", FormatMean),
        new Figure("No current result", column => Format(column.Wanted - column.Runs.Count)),
        new Figure("Failures", column => ListFailures(column.Runs)),
        new Figure("Turns", column => CountTurns(column.Runs)),
        new Figure("Input tokens", column => FormatTokens(SumTokens(column.Runs).Input)),
        new Figure("Output tokens", column => FormatTokens(SumTokens(column.Runs).Output)),
        new Figure("Cache read tokens", column => FormatTokens(SumTokens(column.Runs).CacheRead)),
        new Figure("Reviews", column => column.UsesSkills ? ListReviews(column.Runs) : NoValue),
        new Figure("Wrapper versions", column => ListVersions(column.Runs)),
    ];

    private static string FormatMean(MethodColumn column)
    {
        MethodFigures figures = column.Sum();
        if (figures.Passed == 0)
        {
            return NoValue;
        }

        if (figures.Scored == 0)
        {
            return "not scored";
        }

        string mean = FormatScore(figures);
        return figures.Scored == figures.Passed
            ? mean
            : $"{mean} ({Format(figures.Scored)} of {Format(figures.Passed)} scored)";
    }

    private static string FormatScore(MethodFigures figures) =>
        ((decimal)figures.Points / figures.Scored).ToString(MeanFormat, CultureInfo.InvariantCulture);

    private static IEnumerable<string> SayComparison(FinalsStanding standing)
    {
        Wrapper[] able = [.. standing.Finalists.Where(standing.HasSubagents)];
        string lines = able.Length == 0
            ? "No finalist has subagents, so there is nothing to compare."
            : string.Join('\n', standing.Models.Select(model => SayConclusion(standing, able, model)));
        return ["## Handoff and continuous", lines];
    }

    private static string SayConclusion(FinalsStanding standing, Wrapper[] able, ModelChoice model)
    {
        MethodFigures handoff = SumOver(standing, able, model, ReviewMethod.Handoff);
        MethodFigures continuous = SumOver(standing, able, model, ReviewMethod.Continuous);
        string subject = $"- {model}, context of {Format(standing.ContextSizes[model])} tokens: ";
        return subject + HandoffComparison.Compare(handoff, continuous) switch
        {
            AsGood => "handoff is as good as continuous. " + SayBoth(handoff, continuous),
            NotAsGood => "handoff is not as good as continuous. " + SayBoth(handoff, continuous),
            NoConclusion none => $"no conclusion, because {none.Why}.",
            _ => throw new UnreachableException(),
        };
    }

    private static string SayBoth(MethodFigures handoff, MethodFigures continuous) =>
        $"Handoff: {SayMethod(handoff)}; continuous: {SayMethod(continuous)}.";

    private static string SayMethod(MethodFigures figures) =>
        $"{Format(figures.Passed)} of {Format(figures.Runs)} passed"
        + (figures.Scored == 0 ? "" : $", mean blind score {FormatScore(figures)}");

    private static MethodFigures SumOver(
        FinalsStanding standing,
        Wrapper[] wrappers,
        ModelChoice model,
        ReviewMethod method)
    {
        RunResult[] runs = [.. wrappers.SelectMany(wrapper => standing.Select(wrapper, model, method))];
        return new MethodColumn(method, runs, runs.Length, standing.Scores).Sum();
    }

    private sealed record Figure(string Name, Func<MethodColumn, string> Format);

    private sealed record MethodColumn(
        ReviewMethod Method,
        IReadOnlyList<RunResult> Runs,
        int Wanted,
        IReadOnlyList<RunScore> Scores)
    {
        public bool UsesSkills => Method != ReviewMethod.WithoutSkills;

        public int Passed => Runs.Count(run => run.IsPassed);

        public MethodFigures Sum()
        {
            int[] points =
            [
                .. Scores
                    .Where(score => Runs.Any(run => IsSameRun(run, score.Run)))
                    .Select(score => score.Change.Points),
            ];
            return new MethodFigures(Runs.Count, Passed, points.Length, points.Sum());
        }

        private static bool IsSameRun(RunResult run, RunResult scored) =>
            run.Setup == scored.Setup && run.Ticket == scored.Ticket && run.Repeat == scored.Repeat;
    }
}

public sealed record FinalsReportResult(string Markdown, Winner Winner);
