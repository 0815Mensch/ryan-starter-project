using System.Globalization;

namespace ModelBench;

public static class ClaudeCommand
{
    private const string Tools = "Bash,Edit,Glob,Grep,Read,Write";

    public static IReadOnlyList<string> Arguments(Model model, bool hasSkills, int turnLimit)
    {
        List<string> arguments =
        [
            "-p",
            "--model",
            model.Name,
            "--tools",
            hasSkills ? $"{Tools},Skill" : Tools,
            "--permission-mode",
            "acceptEdits",
            "--strict-mcp-config",
            "--setting-sources",
            hasSkills ? "project" : "",
            "--output-format",
            "stream-json",
            "--verbose",
            "--max-turns",
            turnLimit.ToString(CultureInfo.InvariantCulture),
        ];
        if (!hasSkills)
        {
            arguments.Add("--disable-slash-commands");
        }

        if (Model.Efforts.Contains(model.Level))
        {
            arguments.AddRange(["--effort", model.Level]);
        }

        return arguments;
    }

    public static IReadOnlyDictionary<string, string> Environment(
        Model model,
        IReadOnlyDictionary<string, string> inherited,
        LocalEndpoint? server)
    {
        var environment = inherited
            .Where(pair => !IsClaudeVariable(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        environment["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"] = "1";
        environment["CLAUDE_CODE_DISABLE_AUTO_MEMORY"] = "1";
        environment["CLAUDE_CODE_DISABLE_BUNDLED_SKILLS"] = "1";
        environment["CLAUDE_CODE_DISABLE_CLAUDE_MDS"] = "1";
        if (!model.IsCloud)
        {
            UseServer(environment, model, server);
        }

        return environment;
    }

    private static bool IsClaudeVariable(string name) =>
        name.StartsWith("CLAUDE", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("ANTHROPIC", StringComparison.OrdinalIgnoreCase);

    private static void UseServer(Dictionary<string, string> environment, Model model, LocalEndpoint? server)
    {
        var local = server
            ?? throw new InvalidOperationException($"{model} is a local model and needs a server.");
        environment["ANTHROPIC_BASE_URL"] = local.Url;
        environment["ANTHROPIC_API_KEY"] = "ollama";
        environment["CLAUDE_CONFIG_DIR"] = local.ConfigFolder;
        environment["API_TIMEOUT_MS"] = "1800000";

        environment["ANTHROPIC_DEFAULT_OPUS_MODEL"] = model.Name;
        environment["ANTHROPIC_DEFAULT_SONNET_MODEL"] = model.Name;
        environment["ANTHROPIC_DEFAULT_HAIKU_MODEL"] = model.Name;
        environment["CLAUDE_CODE_SUBAGENT_MODEL"] = model.Name;
    }
}
