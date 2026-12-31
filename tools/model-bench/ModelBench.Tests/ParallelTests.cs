using System.Reflection;
using Xunit.v3;

namespace ModelBench.Tests;

public sealed class ParallelTests
{
    [Fact]
    public void Assert_the_classes_that_build_a_project_run_side_by_side()
    {
        Type[] types = typeof(ParallelTests).Assembly.GetTypes();
        IEnumerable<string?> runningAlone = types
            .SelectMany(type => type.GetCustomAttributes<CollectionDefinitionAttribute>())
            .Where(definition => definition.DisableParallelization)
            .Select(definition => definition.Name);
        Type[] building = [.. types.Where(typeof(IClassFixture<GraderFixture>).IsAssignableFrom)];

        Assert.Equal([ProcessEnvironment.Name], runningAlone);
        Assert.NotEmpty(building);
        Assert.All(
            building.Append(typeof(SelfTestBuildTests)),
            type => Assert.Empty(type.GetCustomAttributes().OfType<ICollectionAttribute>()));
    }
}
