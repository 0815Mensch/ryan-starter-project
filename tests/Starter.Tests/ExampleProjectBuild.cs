namespace Starter.Tests;

public sealed class ExampleProjectBuild
{
    internal IReadOnlyList<Finding> Findings { get; } = ExampleProject.Build();
}
