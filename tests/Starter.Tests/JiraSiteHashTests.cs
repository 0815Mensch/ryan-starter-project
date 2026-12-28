using System.Security.Cryptography;
using System.Text;

namespace Starter.Tests;

public sealed class JiraSiteHashTests
{
    private const int HashCharacters = 12;

    [Fact]
    public void Assert_the_script_carries_the_hash_of_its_site_file()
    {
        string jiraFolder = Path.Combine(Repository.FindRoot(), "tools", "jira");
        string hashLine = $"#:property SharedHash={ComputeHash(Path.Combine(jiraFolder, "JiraSite.cs"))}";

        string[] scriptLines = File.ReadAllLines(Path.Combine(jiraFolder, "Jira.cs"));

        Assert.True(scriptLines.Contains(hashLine), $"tools/jira/Jira.cs needs the line: {hashLine}");
    }

    private static string ComputeHash(string file)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(File.ReadAllText(file).ReplaceLineEndings("\n")));
        return Convert.ToHexStringLower(hash)[..HashCharacters];
    }
}
