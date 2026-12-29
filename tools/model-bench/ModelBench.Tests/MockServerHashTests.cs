using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ModelBench.Tests;

// "dotnet run" does not see a change in a file the hand-started mock server takes from the tests, so
// the server names a hash of those files, and a changed line in it builds it again.
public sealed partial class MockServerHashTests
{
    private const int HashCharacters = 12;

    [Fact]
    public void Assert_the_mock_server_carries_the_hash_of_the_files_it_takes()
    {
        string folder = Path.Combine(LocateBench(), "mock-server");
        string targets = File.ReadAllText(Path.Combine(folder, "Directory.Build.targets"));
        string[] taken = [.. IncludedFile().Matches(targets).Select(match => match.Groups["path"].Value)];

        string hashLine = $"#:property MocksHash={ComputeHash(taken.Select(path => Path.Combine(folder, path)))}";

        Assert.NotEmpty(taken);
        string[] server = File.ReadAllLines(Path.Combine(folder, "MockServer.cs"));
        Assert.True(server.Contains(hashLine), $"MockServer.cs needs the line: {hashLine}");
    }

    private static string LocateBench([CallerFilePath] string thisFile = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(thisFile)) ?? "";

    private static string ComputeHash(IEnumerable<string> files)
    {
        StringBuilder namesAndContents = new StringBuilder();
        foreach (string file in files.Order(StringComparer.Ordinal))
        {
            namesAndContents
                .Append(Path.GetFileName(file))
                .Append('\n')
                .Append(File.ReadAllText(file).ReplaceLineEndings("\n"));
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(namesAndContents.ToString()));
        return Convert.ToHexStringLower(hash)[..HashCharacters];
    }

    [GeneratedRegex(@"Include=""\$\(MSBuildThisFileDirectory\)(?<path>[^""]+\.cs)""", RegexOptions.ExplicitCapture)]
    private static partial Regex IncludedFile();
}
