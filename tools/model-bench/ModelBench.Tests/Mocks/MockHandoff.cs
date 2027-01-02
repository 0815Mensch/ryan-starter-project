namespace ModelBench.Tests.Mocks;

internal static class MockHandoff
{
    public const string SpecFile = "specs/fee/spec.md";

    public const string AskForSpec = $"REVIEW spec; {SpecFile}; none";

    public const string AskForPlan = $"REVIEW plan; {SpecFile}; specs/fee/work/plan.md";

    public const string AskForCode = $"REVIEW code; {SpecFile}; origin/main..HEAD";

    public const string AskForSecurity = $"REVIEW security; {SpecFile}; origin/main..HEAD";

    public const string AskForFinal = $"REVIEW final; {SpecFile}; origin/main..HEAD";

    public const string AskForFix = $"REVIEW fix; {SpecFile}; HEAD~2..HEAD";

    public static MockReviewedRun CreateHandoff(string setup, string[] replies, params string[] reviews) =>
        new MockReviewedRun(reviews)
        {
            Setup = setup,
            FirstReply = replies[0],
            LaterReplies = new Queue<string>(replies[1..]),
        };
}
