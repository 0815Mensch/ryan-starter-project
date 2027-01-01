namespace ModelBench.Judging;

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

        if (!IsShareAtMostOneInTwelveLower(handoff, continuous))
        {
            return new NotAsGood();
        }

        if (handoff.Passed == 0)
        {
            return new NoConclusion("handoff has no passed run to score");
        }

        bool isScoreNear = continuous.Passed == 0 || IsMeanScoreAtMostHalfAPointLower(handoff, continuous);
        return isScoreNear ? new AsGood() : new NotAsGood();
    }

    private static string FindWhyNone(MethodFigures handoff, MethodFigures continuous) =>
        (handoff, continuous) switch
        {
            ({ Runs: 0 }, _) or (_, { Runs: 0 }) => "a method has no run",
            _ when handoff.Scored < handoff.Passed || continuous.Scored < continuous.Passed =>
                "a passed run is not scored: run --judge, then --finals again",
            _ => "",
        };

    private static bool IsShareAtMostOneInTwelveLower(MethodFigures handoff, MethodFigures continuous) =>
        RunsForEachFewerPassed * ((continuous.Passed * handoff.Runs) - (handoff.Passed * continuous.Runs))
            <= handoff.Runs * continuous.Runs;

    private static bool IsMeanScoreAtMostHalfAPointLower(MethodFigures handoff, MethodFigures continuous) =>
        JudgedScore.RoundSum(
            ScorePartsOfAPoint * ((continuous.Points * handoff.Scored) - (handoff.Points * continuous.Scored)))
            <= handoff.Scored * continuous.Scored;
}

public sealed record MethodFigures(int Runs, int Passed, int Scored, decimal Points);

public abstract record Conclusion
{
    private protected Conclusion()
    {
    }
}

public sealed record AsGood : Conclusion;

public sealed record NotAsGood : Conclusion;

public sealed record NoConclusion(string Why) : Conclusion;
