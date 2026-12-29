namespace Starter.Tests;

public class AgentInstructionsTests
{
    private const string Instructions = "AGENTS.md";

    [Fact]
    public void Assert_claude_md_only_imports_agents_md()
    {
        string text = File.ReadAllText(Path.Combine(Repository.FindRoot(), "CLAUDE.md"));

        Assert.Equal($"@{Instructions}", text.TrimEnd('\r', '\n'));
    }

    [Fact]
    public void Assert_agents_md_links_every_skill()
    {
        string root = Repository.FindRoot();
        string instructions = File.ReadAllText(Path.Combine(root, Instructions));

        IEnumerable<string> unlinked = Directory.EnumerateDirectories(Path.Combine(root, ".claude", "skills"))
            .Select(folder => $".claude/skills/{Path.GetFileName(folder)}/SKILL.md")
            .Where(skill => !instructions.Contains($"]({skill})", StringComparison.Ordinal));

        Assert.Empty(unlinked);
    }
}
