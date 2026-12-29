using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ModelBench.Tests;

// "dotnet run" does not see a change in a file that a program with the mock server takes from elsewhere,
// so the program names a hash of those files, and a changed line in it builds it again.
public sealed partial class MockServerHashTests
{
    private const int HashCharacters = 12;

    [Theory]
    [InlineData("mock-server", "MockServer.cs")]
    [InlineData("wrapper-check", "WrapperCheck.cs")]
    public void Assert_a_program_with_the_mock_server_carries_the_hash_of_the_files_it_takes(
        string folderName,
        string programName)
    {
        string folder = Path.Combine(LocateBench(), folderName);
        string targets = File.ReadAllText(Path.Combine(folder, "Directory.Build.targets"));
        string[] taken = [.. IncludedFile().Matches(targets).Select(match => match.Groups["path"].Value)];

        string hashLine = $"#:property MocksHash={ComputeHash(taken.Select(path => Path.Combine(folder, path)))}";

        Assert.NotEmpty(taken);
        string[] program = File.ReadAllLines(Path.Combine(folder, programName));
        Assert.True(program.Contains(hashLine), $"{programName} needs the line: {hashLine}");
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
