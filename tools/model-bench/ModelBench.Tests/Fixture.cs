using System.Runtime.CompilerServices;

namespace ModelBench.Tests;

internal static class Fixture
{
    public static string Read(string name) => File.ReadAllText(Locate(name));

    public static string Locate(string name, [CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(thisFile, "..", "Fixtures", name));
}
