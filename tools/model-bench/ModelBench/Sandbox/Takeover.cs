using System.Security.Cryptography;
using ModelBench.Copies;

namespace ModelBench.Sandbox;

public static class Takeover
{
    private const string LinkMark = "link";

    private const string AnotherNameMark = "another name on Windows";

    private static readonly HashSet<string> NamesInRoot = new HashSet<string>(
        ["tools", .. RepositoryFiles.BuildRuleNames],
        StringComparer.OrdinalIgnoreCase);

    public static TakenOver Create(Workspace written, TemporaryFolder fresh)
    {
        Workspace copy = written.CreateStartToCompareIn(fresh);
        bool hasTouchedRules = !ReadRuleFiles(copy).SequenceEqual(ReadRuleFiles(written));
        copy.ReplaceFilesWith(written, isKept: IsRuleFile);
        return new TakenOver(copy, hasTouchedRules);
    }

    public static bool IsRuleFile(string file) => IsAmongTheRules(file) || WindowsNames.HasAnotherName(file);

    private static bool IsAmongTheRules(string file) =>
        NamesInRoot.Contains(file.Split('/')[0]) || InstructionFiles.Contain(file);

    private static IEnumerable<RuleFile> ReadRuleFiles(Workspace workspace) =>
        workspace.ListModelFiles().Where(IsAmongTheRules).Select(file => ReadRuleFile(workspace.Root, file));

    private static RuleFile ReadRuleFile(string root, string file)
    {
        if (WindowsNames.HasAnotherName(file))
        {
            return new RuleFile(file, AnotherNameMark);
        }

        string path = Path.Combine(root, file);
        bool isLink = FileSystemEntries.IsLink(File.GetAttributes(path));
        return new RuleFile(file, isLink ? LinkMark : HashContent(path));
    }

    private static string HashContent(string path)
    {
        using FileStream content = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(content));
    }

    private sealed record RuleFile(string Path, string Content);
}

public sealed record TakenOver(Workspace Copy, bool HasTouchedRules);
