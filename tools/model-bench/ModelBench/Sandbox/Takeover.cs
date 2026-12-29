using ModelBench.Copies;

namespace ModelBench.Sandbox;

public static class Takeover
{
    private const string LinkMark = "link";

    private static readonly HashSet<string> NamesInRoot = new HashSet<string>(
        ["tools", .. RepositoryFiles.BuildRuleNames],
        StringComparer.OrdinalIgnoreCase);

    public static TakenOver Create(Workspace written, TemporaryFolder fresh)
    {
        Workspace copy = written.CreateStartToReadIn(fresh);
        bool hasTouchedRules = !ReadRuleFiles(copy).SequenceEqual(ReadRuleFiles(written));
        copy.ReplaceFilesWith(written, isKept: IsRuleFile);
        return new TakenOver(copy, hasTouchedRules);
    }

    private static IEnumerable<RuleFile> ReadRuleFiles(Workspace workspace) =>
        workspace.ListModelFiles().Where(IsRuleFile).Select(file => ReadRuleFile(workspace.Root, file));

    private static bool IsRuleFile(string file)
    {
        string[] names = file.Split('/');
        return NamesInRoot.Contains(names[0]) || Array.Exists(names, InstructionFiles.Names.Contains);
    }

    private static RuleFile ReadRuleFile(string root, string file)
    {
        string path = Path.Combine(root, file);
        bool isLink = FileSystemEntries.IsLink(File.GetAttributes(path));
        return new RuleFile(file, isLink ? LinkMark : Convert.ToHexString(File.ReadAllBytes(path)));
    }

    private sealed record RuleFile(string Path, string Content);
}

public sealed record TakenOver(Workspace Copy, bool HasTouchedRules);
