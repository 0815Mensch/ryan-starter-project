using System.Security.Cryptography;
using System.Text;

namespace Starter.Tests;

public sealed class SharedCodeHashTests : IDisposable
{
    private const int HashCharacters = 12;

    private const string SharedCodeSwitchLine = "#:property UsesSharedTools=true";

    private const string SharedFolderName = "shared";

    private const string SoupFile = "soup.cs";

    private const string Recipe = "chop\nsimmer\n";

    private readonly string _sharedFolder = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_sharedFolder, recursive: true);

    [Fact]
    public void Assert_each_tool_with_shared_code_carries_its_hash()
    {
        string toolsFolder = Path.Combine(Repository.FindRoot(), "tools");
        string hashLine = $"#:property SharedHash={ComputeHash(Path.Combine(toolsFolder, SharedFolderName))}";

        string[] toolsWithSharedCode = Directory.GetFiles(toolsFolder, "*.cs", SearchOption.AllDirectories)
            .Where(UsesSharedCode)
            .ToArray();

        Assert.NotEmpty(toolsWithSharedCode);
        Assert.All(
            toolsWithSharedCode,
            tool => Assert.True(File.ReadAllLines(tool).Contains(hashLine), $"{tool} needs the line: {hashLine}"));
    }

    [Fact]
    public void Assert_each_tool_with_more_files_carries_their_hash()
    {
        string toolsFolder = Path.Combine(Repository.FindRoot(), "tools");

        string[][] toolsWithMoreFiles = Directory.GetDirectories(toolsFolder)
            .Where(folder => Path.GetFileName(folder) != SharedFolderName)
            .Select(folder => Directory.GetFiles(folder, "*.cs"))
            .Where(files => files.Length > 1)
            .ToArray();

        Assert.NotEmpty(toolsWithMoreFiles);
        Assert.All(toolsWithMoreFiles, files =>
        {
            string tool = Assert.Single(files, IsEntryFile);
            string hashLine = $"#:property ToolHash={ComputeHash(files.Where(file => file != tool))}";
            Assert.True(File.ReadAllLines(tool).Contains(hashLine), $"{tool} needs the line: {hashLine}");
        });
    }

    [Fact]
    public void Assert_the_hash_is_the_same_with_windows_line_endings()
    {
        WriteSharedFile(name: SoupFile, content: Recipe);
        string hashWithUnixEndings = ComputeHash(_sharedFolder);

        WriteSharedFile(name: SoupFile, content: Recipe.ReplaceLineEndings("\r\n"));

        Assert.Equal(hashWithUnixEndings, ComputeHash(_sharedFolder));
    }

    [Fact]
    public void Assert_a_renamed_file_changes_the_hash()
    {
        WriteSharedFile(name: SoupFile, content: Recipe);
        string hashBefore = ComputeHash(_sharedFolder);

        File.Move(Path.Combine(_sharedFolder, SoupFile), Path.Combine(_sharedFolder, "stew.cs"));

        Assert.NotEqual(hashBefore, ComputeHash(_sharedFolder));
    }

    [Fact]
    public void Assert_an_added_empty_file_changes_the_hash()
    {
        WriteSharedFile(name: SoupFile, content: Recipe);
        string hashBefore = ComputeHash(_sharedFolder);

        WriteSharedFile(name: "bread.cs", content: "");

        Assert.NotEqual(hashBefore, ComputeHash(_sharedFolder));
    }

    private static bool UsesSharedCode(string tool) =>
        File.ReadAllLines(tool).Contains(SharedCodeSwitchLine, StringComparer.OrdinalIgnoreCase);

    private static bool IsEntryFile(string file) =>
        File.ReadLines(file).Any(line => line.StartsWith("#:property ", StringComparison.Ordinal));

    private static string ComputeHash(string folder) => ComputeHash(Directory.GetFiles(folder, "*.cs"));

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

    private void WriteSharedFile(string name, string content) =>
        File.WriteAllText(Path.Combine(_sharedFolder, name), content);
}
