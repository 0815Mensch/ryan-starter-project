using Xunit.v3;

namespace ModelBench.Tests;

public sealed class SlowestClassesFirstTests
{
    [Fact]
    public void Assert_the_slowest_classes_start_before_the_others_which_keep_their_order()
    {
        IXunitTestAssembly tests = Assert.IsAssignableFrom<IXunitTestAssembly>(TestContext.Current.TestAssembly);
        CollectionPerClassTestCollectionFactory collections = new CollectionPerClassTestCollectionFactory(tests);
        IXunitTestCollection quick = collections.Get(typeof(WritablePathsTests));
        IXunitTestCollection alsoQuick = collections.Get(typeof(CommandLineTests));
        IXunitTestCollection slow = collections.Get(typeof(GraderTests));
        IXunitTestCollection slowest = collections.Get(typeof(ReviewTestTests));

        ITestCollectionOrderer? orderer = RegisteredEngineConfig.GetAssemblyTestCollectionOrderer(tests.Assembly);

        Assert.NotNull(orderer);
        Assert.Equal(
            [slowest, slow, quick, alsoQuick],
            orderer.OrderTestCollections([quick, slow, alsoQuick, slowest]));
    }
}
