namespace ModelBench.Judging;

/// <summary>Whether reviews by handoff were as good as by a continuous worker (criterion of the spec).</summary>
public static class HandoffComparison
{
    private const int RunsForEachFewerPassed = 12;

    private const int ScorePartsOfAPoint = 2;

    public static Conclusion Compare(MethodFigures handoff, MethodFigures continuous)
    {
        string why = FindWhyNone(handoff, continuous);
        if (why.Length > 0)
        {
            return new NoConclusion(why);
        }

        if (!HasEnoughPassed(handoff, continuous))
        {
            return new NotAsGood();
        }

        if (handoff.Passed == 0)
        {
            return new NoConclusion("handoff has no passed run to score");
        }

        return continuous.Passed == 0 || HasScoreNear(handoff, continuous) ? new AsGood() : new NotAsGood();
    }

    private static string FindWhyNone(MethodFigures handoff, MethodFigures continuous) =>
        (handoff, continuous) switch
        {
            ({ Runs: 0 }, _) or (_, { Runs: 0 }) => "a method has no run",
            _ when handoff.Scored < handoff.Passed || continuous.Scored < continuous.Passed =>
                "a passed run is not scored: run --judge, then --finals again",
            _ => "",
        };

    // The shares of passed runs differ by at most 1 in 12, in whole numbers so that the limit is exact.
    private static bool HasEnoughPassed(MethodFigures handoff, MethodFigures continuous) =>
        RunsForEachFewerPassed * ((continuous.Passed * handoff.Runs) - (handoff.Passed * continuous.Runs))
            <= handoff.Runs * continuous.Runs;

    // The mean scores differ by at most half a point, in whole numbers for the same reason.
    private static bool HasScoreNear(MethodFigures handoff, MethodFigures continuous) =>
        ScorePartsOfAPoint * ((continuous.Points * handoff.Scored) - (handoff.Points * continuous.Scored))
            <= handoff.Scored * continuous.Scored;
}

public sealed record MethodFigures(int Runs, int Passed, int Scored, int Points);

public abstract record Conclusion
{
    private protected Conclusion()
    {
    }
}

public sealed record AsGood : Conclusion;

public sealed record NotAsGood : Conclusion;

public sealed record NoConclusion(string Why) : Conclusion;
