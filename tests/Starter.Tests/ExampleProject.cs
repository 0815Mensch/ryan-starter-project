using System.Text.RegularExpressions;

namespace Starter.Tests;

internal static class ExampleProject
{
    private const string FixturesFolder = "tests/Starter.Tests/Fixtures";

    private const string ExampleFolder = "MovedRules";

    private const string ProjectFile = "Example.csproj";

    private const string CodeFileEnding = ".cs";

    public static IReadOnlyList<Finding> Build(params string[] properties)
    {
        ProgramRun build = StarterRules.BuildInNewFolder(
            CopyFixtures,
            [ProjectFile, "-p:TreatWarningsAsErrors=false", .. properties.Select(property => $"-p:{property}")]);
        return build.ExitCode == 0
            ? ReadFindings(build.Output)
            : throw new InvalidOperationException($"The example project did not build:\n{build.Output}");
    }

    public static IEnumerable<string> FindForms(MovedRule rule) =>
        ListFixtures().Where(file => file.StartsWith($"{rule.SonarId}_", StringComparison.Ordinal));

    private static void CopyFixtures(string folder)
    {
        foreach (string file in ListFixtures())
        {
            FixtureFiles.CopyTo($"{ExampleFolder}/{file}", Path.Combine(folder, file));
        }
    }

    private static IEnumerable<string> ListFixtures() => Directory
        .EnumerateFiles(Path.Combine(Repository.FindRoot(), FixturesFolder, ExampleFolder))
        .Select(path => Path.GetFileNameWithoutExtension(path));

    private static List<Finding> ReadFindings(string output) => Regex
        .Matches(output, @"^\s*(?<origin>.+?)(\(\d+,\d+\))?\s*: warning (?<id>\w+):", RegexOptions.Multiline)
        .Select(match => new Finding(FindCodeFileName(match.Groups["origin"].Value), match.Groups["id"].Value))
        .Distinct()
        .ToList();

    private static string? FindCodeFileName(string origin) =>
        origin.EndsWith(CodeFileEnding, StringComparison.Ordinal) ? Path.GetFileName(origin) : null;
}

internal sealed record Finding(string? File, string Id);
