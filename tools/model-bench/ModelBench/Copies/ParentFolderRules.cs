namespace ModelBench.Copies;

public static class ParentFolderRules
{
    private static readonly string[] BuildRules =
    [
        ".git",
        ".globalconfig",
        "Directory.Build.rsp",
        "Directory.Build.props",
        "Directory.Build.targets",
        "Directory.Solution.props",
        "Directory.Solution.targets",
        "Directory.Packages.props",
        ".editorconfig",
        "global.json",
        "nuget.config",
        "NuGet.config",
        "NuGet.Config",
    ];

    private static readonly string[] Instructions =
        ["CLAUDE.md", Path.Combine(".claude", "CLAUDE.md"), Path.Combine(".claude", "rules")];

    public static void ThrowIfAnyApply(string workFolder, CopyKind kind)
    {
        string[] names = kind == CopyKind.WithoutSkills
            ? BuildRules
            : [.. BuildRules, .. Instructions];
        string? found = FileSystemEntries.ListWithParents(new DirectoryInfo(workFolder))
            .SelectMany(folder => names.Select(name => Path.Combine(folder.FullName, name)))
            .FirstOrDefault(Path.Exists);
        if (found is not null)
        {
            throw new InvalidOperationException($"No copy below a repository, build rules or instructions: {found}");
        }
    }
}
