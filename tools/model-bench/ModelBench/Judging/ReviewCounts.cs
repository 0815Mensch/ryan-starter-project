using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static class ReviewCounts
{
    public static IEnumerable<string> ListPerRun(IEnumerable<RunResult> runs) =>
        ListPerRun(runs
            .Where(run => Setup.FromFolderName(run.Setup).UsesSkills)
            .Select(run => new RunReviews(run.Ticket, run.Repeat, run.ReviewKinds)));

    public static IEnumerable<string> ListPerRun(IEnumerable<RunReviews> runs) =>
        runs
            .OrderBy(run => run.Ticket, StringComparer.Ordinal)
            .ThenBy(run => run.Repeat)
            .Select(run => run.Kinds.Count.ToString(CultureInfo.InvariantCulture));
}

public sealed record RunReviews(string Ticket, int Repeat, IReadOnlyList<string> Kinds);
