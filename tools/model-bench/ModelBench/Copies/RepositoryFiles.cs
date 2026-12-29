namespace ModelBench.Copies;

public sealed record RepositoryFiles(string Root)
{
    public static readonly IReadOnlyList<string> BuildRuleNames =
    [
        "Directory.Build.props",
        ".editorconfig",
        ".gitignore",
        ".gitattributes",
        "Analyzers.globalconfig",
        "CodeMetricsConfig.txt",
        "SonarLint.xml",
        "global.json",
    ];

    public string BenchFolder => Path.Combine(Root, "tools", "model-bench");

    public string ProjectFolder => Path.Combine(BenchFolder, "project");

    public IReadOnlyList<string> BuildRules => [.. BuildRuleNames.Select(name => Path.Combine(Root, name))];

    public string ReadPrompt(string name) => File.ReadAllText(Path.Combine(BenchFolder, name)).TrimEnd();

    public string LocateSkillFolder(string name) => Path.Combine(Root, ".claude", "skills", name);
}
