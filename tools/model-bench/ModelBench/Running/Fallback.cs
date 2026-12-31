namespace ModelBench.Running;

public static class Fallback
{
    private const int RunsPerNeededSuccess = 5;

    public static bool IsDue(int successes, int attempts) => successes * RunsPerNeededSuccess < attempts;

    public static bool IsDue(IReadOnlyList<RunResult> stored, int wanted) =>
        stored.Count == wanted && IsDue(stored.Count(run => run.IsPassed), wanted);
}
