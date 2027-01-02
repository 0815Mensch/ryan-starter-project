using ModelBench.Running;

namespace ModelBench.Judging;

internal static class RepeatWeighing
{
    public static Func<T, decimal> WeighBy<T>(IReadOnlyCollection<T> runs, Func<T, string> unit)
    {
        Dictionary<string, int> counts = runs.CountBy(unit, StringComparer.Ordinal).ToDictionary();
        return run => counts[unit(run)] <= Ladder.RunsPerTicket
            ? 1
            : (decimal)Ladder.RunsPerTicket / counts[unit(run)];
    }

    public static bool HasFurther(IEnumerable<int> repeats) => repeats.Any(repeat => !Ladder.IsDeciding(repeat));

    public static string Note(string weighed) =>
        $"Rows with further repeats: order, score and tie tokens weigh each {weighed} of it; "
        + "the counts and the token figure are of all runs.";
}
