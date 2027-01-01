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

    public static string Read(RepositoryFiles files, Setup setup) => setup.UsesSkills
        ? string.Join(
            "\n\n",
            SkillFiles.Select(file => TagFile(file, File.ReadAllText(Path.Combine(files.Root, file)))))
        : files.ReadPrompt(BenchPrompt);

    public static string TagFile(string path, string text) =>
        $"<file path=\"{path}\">\n{text.ReplaceLineEndings("\n").TrimEnd()}\n</file>";
}
