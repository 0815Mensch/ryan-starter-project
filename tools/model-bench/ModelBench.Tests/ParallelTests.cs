using System.Reflection;
using Xunit.v3;

namespace ModelBench.Tests;

public sealed class ParallelTests
{
    [Fact]
    public void Assert_the_classes_that_build_a_project_run_side_by_side()
    {
        Type[] types = typeof(ParallelTests).Assembly.GetTypes();
        IEnumerable<string> runningAlone = types
            .Select(type => type.GetCustomAttribute<CollectionDefinitionAttribute>())
            .Where(definition => definition is { DisableParallelization: true })
            .Select(definition => definition!.Name!);
        Type[] building = [.. types.Where(typeof(IClassFixture<GraderFixture>).IsAssignableFrom)];

        Assert.Equal([ProcessEnvironment.Name], runningAlone);
        Assert.NotEmpty(building);
        Assert.All(building, type => Assert.Empty(type.GetCustomAttributes().OfType<ICollectionAttribute>()));
    }
}
