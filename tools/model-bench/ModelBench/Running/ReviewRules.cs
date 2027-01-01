using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static class ReviewRules
{
    private const string BenchPrompt = "review.md";

    private static readonly string[] SkillFiles =
    [
        ".claude/skills/review-pass/SKILL.md",
        ".claude/skills/review-pass/kinds.md",
        ".claude/skills/coding-guidelines/SKILL.md",
        ".claude/skills/coding-guidelines/clean-csharp.md",
        ".claude/skills/coding-guidelines/clean-shell.md",
        ".claude/skills/coding-guidelines/clean-python.md",
        ".claude/skills/writing-code-well/SKILL.md",
        ".claude/skills/spec-driven-development/SKILL.md",
        ".claude/skills/reviewing-work/SKILL.md",
    ];

    // A spec review reads review-pass and its kinds, and no other file is named for it.
    private static readonly string[] SpecFiles =
    [
        ".claude/skills/review-pass/SKILL.md",
        ".claude/skills/review-pass/kinds.md",
    ];

    public static string Read(RepositoryFiles files, Setup setup) => setup.UsesSkills
        ? Tagged(files, SkillFiles)
        : files.ReadPrompt(BenchPrompt);

    public static string ReadForSpec(RepositoryFiles files) => Tagged(files, SpecFiles);

    private static string Tagged(RepositoryFiles files, IEnumerable<string> paths) => string.Join(
        "\n\n",
        paths.Select(file => TagFile(file, File.ReadAllText(Path.Combine(files.Root, file)))));

    public static string TagFile(string path, string text) =>
        $"<file path=\"{path}\">\n{text.ReplaceLineEndings("\n").TrimEnd()}\n</file>";
}
