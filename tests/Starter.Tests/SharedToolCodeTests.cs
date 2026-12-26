using System.Security.Cryptography;
using System.Text;

namespace Starter.Tests;

public sealed class SharedToolCodeTests : IDisposable
{
    private const int HashLength = 12;

    private const string UsesSharedCode = "#:property UsesSharedTools=true";

    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Assert_each_tool_with_shared_code_carries_its_hash()
    {
        string tools = Path.Combine(Repository.FindRoot(), "tools");
        string expected = $"#:property SharedHash={ComputeHash(Path.Combine(tools, "shared"))}";

        string[] users = Directory.GetFiles(tools, "*.cs", SearchOption.AllDirectories)
            .Where(file => File.ReadAllLines(file).Contains(UsesSharedCode, StringComparer.OrdinalIgnoreCase))
            .ToArray();

        Assert.NotEmpty(users);
        Assert.All(users, tool => Assert.True(
            File.ReadAllLines(tool).Contains(expected),
            $"{tool} needs the line: {expected}"));
    }

    [Fact]
    public void Assert_the_hash_is_the_same_with_windows_line_endings()
    {
        Write("a.cs", "one\ntwo\n");
        string unix = ComputeHash(_folder);

        Write("a.cs", "one\r\ntwo\r\n");

        Assert.Equal(unix, ComputeHash(_folder));
    }

    [Fact]
    public void Assert_a_renamed_or_added_file_changes_the_hash()
    {
        Write("a.cs", "one\n");
        string first = ComputeHash(_folder);

        File.Move(Path.Combine(_folder, "a.cs"), Path.Combine(_folder, "b.cs"));
        string renamed = ComputeHash(_folder);
        Write("c.cs", "");
        string added = ComputeHash(_folder);

        Assert.NotEqual(first, renamed);
        Assert.NotEqual(renamed, added);
    }

    private static string ComputeHash(string folder)
    {
        StringBuilder all = new StringBuilder();
        foreach (string file in Directory.GetFiles(folder, "*.cs").Order(StringComparer.Ordinal))
        {
            all.Append(Path.GetFileName(file)).Append('\n').Append(File.ReadAllText(file).ReplaceLineEndings("\n"));
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(all.ToString()));
        return Convert.ToHexStringLower(hash)[..HashLength];
    }

    private void Write(string file, string content) => File.WriteAllText(Path.Combine(_folder, file), content);
}
