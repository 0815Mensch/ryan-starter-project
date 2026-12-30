namespace ModelBench.Sandbox;

public static class InstructionFiles
{
    public static readonly IReadOnlySet<string> Names = new HashSet<string>(
        [
            "CLAUDE.md",
            "CLAUDE.local.md",
            "AGENTS.md",
            "AGENTS.override.md",
            "CONTEXT.md",
            "REVIEW.md",
            "QWEN.local.md",
            ".env",
            ".claude",
            ".mcp.json",
            ".githooks",
            "QWEN.md",
            ".goosehints",
            ".agents",
            ".codex",
            ".pi",
            ".opencode",
            "opencode.json",
            "opencode.jsonc",
            ".qwen",
            ".goose",
            ".config/goose",
            ".qwenignore",
            ".agentignore",
            ".aiignore",
            ".gooseignore",
            ".ignore",
            ".rgignore",
            ".fdignore",
        ],
        StringComparer.OrdinalIgnoreCase);

    private static readonly string[] NamesInPath = [.. Names.Select(name => $"/{name}/")];

    public static bool Contain(string file)
    {
        string path = $"/{file}/";
        return Array.Exists(NamesInPath, name => path.Contains(name, StringComparison.OrdinalIgnoreCase));
    }
}
