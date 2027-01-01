using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Tests.Mocks;

internal static class MockSkills
{
    public const string Story = "As a member, I want a fair fee, so that I come back.";

    public const string InScope = "- The fee in `Fee.cs`";

    public const string OutOfScope = "- Overdue lists";

    public const string Criteria =
        "- [ ] Given a late tool, then the fee is <50> cents.\n- [ ] Given a tool in time, then it is 0.";

    public const string PullRequestTool = "tools/pr-status/PrStatus.cs";

    public const string StartedTool = "tools/wait-job/WaitJob.cs";

    public static readonly IReadOnlyList<string> ReviewRuleFiles =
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

    private static readonly RepositoryFiles Real = new RepositoryFiles(Fixture.Locate("../../../../.."));

    public static void Write(RepositoryFiles files)
    {
        TestFile.Write(Path.Combine(files.Root, ".claude/agents/reviewer.md"), "# Reviewer\n");
        TestFile.Write(Path.Combine(files.Root, ".claude/hooks/block-merge.sh"), "exit 0\n");
        TestFile.Write(Path.Combine(files.Root, ".claude/settings.json"), "{}\n");
        TestFile.Write(Path.Combine(files.Root, StartedTool), "// waits\n");
        TestFile.Write(Path.Combine(files.Root, "tools/wait-job/packages.lock.json"), "{}\n");
        TestFile.Write(Path.Combine(files.Root, PullRequestTool), "// asks GitHub\n");
        TestFile.Write(Path.Combine(files.Root, "tools/shared/GitHub.cs"), "// shared\n");
        foreach (string file in ReviewRuleFiles)
        {
            TestFile.Write(Path.Combine(files.Root, file), $"Rules of {file}.\n");
        }

        CopyReal(files, ".githooks/install");
        CopyReal(files, ".githooks/pre-push");
        WriteBrief(files);
    }

    public static void WriteInstallThatLeaves(string mark, RepositoryFiles files) =>
        TestFile.Write(
            Path.Combine(files.Root, ".githooks/install"),
            $"echo installed >> '{mark.Replace('\\', '/')}'\n");

    public static void WriteBrief(RepositoryFiles files)
    {
        foreach (string name in new[] { WriterBrief.FileName, WriterBrief.SpecFileName })
        {
            TestFile.Write(Path.Combine(files.BenchFolder, name), Real.ReadPrompt(name));
        }
    }

    public static void WriteStory(Ticket ticket) =>
        TestFile.Write(
            Path.Combine(ticket.Folder, "ticket.md"),
            $"""
             {MockRepository.TicketTitle}

             ## Story
             {Story}

             ## In scope
             {InScope}

             ## Out of scope
             {OutOfScope}

             ## Acceptance criteria
             {Criteria}
             """);

    public static void AddSkilledTicket(MockRepository repository, string name)
    {
        repository.AddTicket(name);
        WriteStory(Ticket.ReadAll(repository.Files.BenchFolder).Single(ticket => ticket.Name == name));
    }

    private static void CopyReal(RepositoryFiles files, string name) =>
        TestFile.Write(Path.Combine(files.Root, name), File.ReadAllText(Path.Combine(Real.Root, name)));
}
