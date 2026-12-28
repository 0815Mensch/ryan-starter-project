namespace ModelBench.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public static class BuildTests
{
    public const string Name = "Tests that build a project";
}
