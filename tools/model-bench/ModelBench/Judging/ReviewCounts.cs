using System.Globalization;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static class ReviewCounts
{
    public static IEnumerable<string> ListPerRun(IEnumerable<RunResult> runs) =>
        runs
            .Where(run => Setup.FromFolderName(run.Setup).UsesSkills)
            .OrderBy(run => run.Ticket, StringComparer.Ordinal)
            .ThenBy(run => run.Repeat)
            .Select(run => run.ReviewKinds.Count.ToString(CultureInfo.InvariantCulture));
}
