namespace Starter.Tests;

public sealed class ExampleProjectBuild
{
    // The BinaryFormatter examples do not compile without it.
    private const string AllowBinaryFormatter = "EnableUnsafeBinaryFormatterSerialization=true";

    internal IReadOnlyList<Finding> Findings { get; } =
    [
        .. ExampleProject.Build(AllowBinaryFormatter),
        // A project-wide rule about the version reports only in a project without one.
        .. ExampleProject.Build(AllowBinaryFormatter, "GenerateAssemblyVersionAttribute=false"),
    ];
}
