namespace Starter.Tests;

internal static class FixtureFiles
{
    private const string FixturesFolder = "tests/Starter.Tests/Fixtures";

    private const string FixtureEnding = ".txt";

    public static string ReadText(string fixture) => File.ReadAllText(BuildPath(fixture));

    public static void CopyTo(string fixture, string target) => File.Copy(BuildPath(fixture), target);

    public static IEnumerable<string> ListNames(string folder) => Directory
        .EnumerateFiles(Path.Combine(Repository.FindRoot(), FixturesFolder, folder))
        .Select(path => Path.GetFileNameWithoutExtension(path));

    private static string BuildPath(string fixture) =>
        Path.Combine(Repository.FindRoot(), FixturesFolder, fixture + FixtureEnding);
}
