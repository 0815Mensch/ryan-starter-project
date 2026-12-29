namespace Starter.Tests;

public sealed class ExampleProjectBuild
{
    private const string AllowBinaryFormatter = "EnableUnsafeBinaryFormatterSerialization=true";
    private const string WithoutVersion = "GenerateAssemblyVersionAttribute=false";

    internal IReadOnlyList<Finding> Findings { get; } =
    [
        .. ExampleProject.Build(AllowBinaryFormatter),
        .. ExampleProject.Build(AllowBinaryFormatter, WithoutVersion),
    ];
}
