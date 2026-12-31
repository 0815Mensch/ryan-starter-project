using System.IO.Enumeration;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;
using Xunit.v3;

namespace ModelBench.Tests;

public sealed partial class BenchPartsTests : IDisposable
{
    private const string DoesNothing = "#!/bin/sh\n";

    private const string TestArgumentsFile = "test-arguments";

    private const string KeepsTestArguments =
        $"""
        #!/bin/sh
        [ "$1" != test ] || printf '%s\n' "$@" >{TestArgumentsFile}
        """;

    private static readonly string Repository = Fixture.Locate("../../../..");

    private static readonly string[] MockPrograms = ["env", "git", "uv"];

    private readonly TemporaryFolder _checkout = TemporaryFolder.Create("test-parts");

    private string Programs => Path.Combine(_checkout.Path, "bin");

    public void Dispose() => _checkout.Dispose();

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_every_test_class_runs_in_exactly_one_part_of_CI()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The parts are a shell script that only CI runs one by one.");
        WriteMockCheckout();
        Dictionary<string, PartFilter> filters = new Dictionary<string, PartFilter>();
        foreach (string part in ReadPartsInCi())
        {
            filters[part] = await ReadFilterAsync(part);
        }

        string[] testClasses = FindTestClasses();

        Assert.Contains(typeof(BenchPartsTests).FullName, testClasses);
        Assert.Empty(testClasses
            .Select(testClass => (Name: testClass, Parts: filters.Where(filter => filter.Value.Selects(testClass))))
            .Where(placed => placed.Parts.Count() != 1)
            .Select(placed => $"{placed.Name} runs in: {string.Join(", ", placed.Parts.Select(part => part.Key))}"));
    }

    [GeneratedRegex(@"^ *part: \[(?<parts>.*)\]$", RegexOptions.Multiline)]
    private static partial Regex PartsLine { get; }

    private static string[] ReadPartsInCi()
    {
        Match line = PartsLine.Match(File.ReadAllText(Path.Combine(Repository, ".github/workflows/ci.yml")));
        Assert.True(line.Success, "ci.yml has no line 'part: [...]' that names the parts.");
        return line.Groups["parts"].Value.Split(", ");
    }

    private static string[] FindTestClasses() =>
    [
        .. typeof(BenchPartsTests).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && Array.Exists(type.GetMethods(), IsTest))
            .Select(type => type.FullName!),
    ];

    private static bool IsTest(MethodInfo method) => method.GetCustomAttributes().OfType<IFactAttribute>().Any();

    [UnsupportedOSPlatform("windows")]
    private void WriteMockCheckout()
    {
        foreach (string program in MockPrograms)
        {
            TestFile.WriteProgram(path: Path.Combine(Programs, program), text: DoesNothing);
        }

        TestFile.WriteProgram(path: Path.Combine(Programs, "dotnet"), text: KeepsTestArguments);
        TestFile.Write(
            path: Path.Combine(_checkout.Path, ".githooks/check"),
            text: File.ReadAllText(Path.Combine(Repository, ".githooks/check")));
        TestFile.Write(path: Path.Combine(_checkout.Path, ".githooks/select-tests.sh"), text: "");
        TestFile.Write(path: Path.Combine(_checkout.Path, ".githooks/passed-check.sh"), text: "");
    }

    private async Task<PartFilter> ReadFilterAsync(string part)
    {
        Finished finished = Assert.IsType<Finished>(await ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "sh",
            Arguments: [".githooks/check", part],
            Environment: new Dictionary<string, string>
            {
                ["PATH"] = $"{Programs}:{UserEnvironment.Read()["PATH"]}",
            },
            Folder: _checkout.Path,
            Input: "",
            TimeLimit: GraderFixture.Generous)));
        Assert.True(finished.ExitCode == 0, finished.Output + finished.Errors);
        string[] arguments = await File.ReadAllLinesAsync(
            Path.Combine(_checkout.Path, TestArgumentsFile),
            TestContext.Current.CancellationToken);
        return new PartFilter(
            Included: ReadValues(arguments, "--filter-class"),
            Excluded: ReadValues(arguments, "--filter-not-class"));
    }

    private static string[] ReadValues(string[] arguments, string option) =>
    [
        .. arguments
            .SkipWhile(argument => argument != option)
            .Skip(1)
            .TakeWhile(argument => !argument.StartsWith("--", StringComparison.Ordinal)),
    ];

    private sealed record PartFilter(string[] Included, string[] Excluded)
    {
        public bool Selects(string testClass) =>
            (Included.Length == 0 || IsNamedBy(Included, testClass)) && !IsNamedBy(Excluded, testClass);

        private static bool IsNamedBy(string[] patterns, string testClass) =>
            Array.Exists(
                patterns,
                pattern => FileSystemName.MatchesSimpleExpression(expression: pattern, name: testClass));
    }
}
