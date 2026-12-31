using Xunit.Sdk;
using Xunit.v3;

[assembly: TestCollectionOrderer(typeof(ModelBench.Tests.SlowestClassesFirst))]

namespace ModelBench.Tests;

public sealed class SlowestClassesFirst : ITestCollectionOrderer
{
    private static readonly Type[] Slowest =
    [
        typeof(ReviewTestTests),
        typeof(SharedReviewTestTests),
        typeof(FinalsTests),
        typeof(FinalsFallbackTests),
        typeof(BubblewrapRunTests),
        typeof(GraderTests),
        typeof(ScreenTests),
        typeof(GraderFailureTests),
        typeof(BubblewrapProjectTests),
        typeof(SkilledShellRulesTests),
        typeof(SelfTestBuildTests),
        typeof(GraderRestoreTests),
    ];

    public IReadOnlyCollection<TTestCollection> OrderTestCollections<TTestCollection>(
        IReadOnlyCollection<TTestCollection> testCollections)
        where TTestCollection : ITestCollection =>
        [.. testCollections.OrderBy(collection => FindPlace(collection.TestCollectionDisplayName))];

    private static int FindPlace(string displayName)
    {
        int place = Array.FindIndex(
            Slowest,
            type => displayName.Contains($" {type.FullName} ", StringComparison.Ordinal));
        return place < 0 ? Slowest.Length : place;
    }
}
