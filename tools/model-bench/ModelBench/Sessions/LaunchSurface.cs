using System.Text.Json;
using ModelBench.Copies;

namespace ModelBench.Sessions;

public sealed record LaunchSurface(
    IReadOnlyList<string> Tools,
    IReadOnlyList<string> McpServers,
    IReadOnlyList<string> SlashCommands,
    IReadOnlyList<string> Skills,
    IReadOnlyList<string> Plugins,
    IReadOnlyList<string> Agents)
{
    private const string TelemetryPlugin = "cc-plugin-telemetry"; // CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC drops it.

    private const string SubagentToolInList = "Task"; // Claude Code lists its tool `Agent` under this name.

    private static readonly string[] FileShellAndTodoTools =
        ["Bash", "Edit", "Glob", "Grep", "Read", ClaudeCommand.TodoTool, "Write"];

    private static readonly string[] BuiltInPlugins =
    [
        "cc-plugin-agents-md",
        "cc-plugin-flag",
        "cc-plugin-flag-gate",
        "cc-plugin-plugin-authoring",
        "cc-plugin-privacy",
        TelemetryPlugin,
        "cc-plugin-verbs",
    ];

    private static readonly string[] BuiltInAgents =
        ["Explore", "Plan", "claude", "general-purpose", "statusline-setup"];

    private static readonly string[] RepositoryAgents = ["reviewer", "text-reviewer"];

    private static readonly string[] BuiltInSkills = ["doctor", "plugin-authoring"];

    private static readonly string[] RepositorySkills =
    [
        "brainstorming",
        "coding-guidelines",
        "coordinating-subagents",
        "debugging",
        "handling-pr-feedback",
        "handling-tickets",
        "project-setup",
        "review-pass",
        "reviewing-work",
        "spec-driven-development",
        "writing-code-well",
        "writing-plans",
        "writing-pr-descriptions",
    ];

    private static readonly string[] BuiltInCommands =
    [
        "__remote-workflow",
        "agents",
        "auto-mode-setup",
        "autocompact",
        "clear",
        "color",
        "compact",
        "config",
        "context",
        "effort",
        "fast",
        "focus",
        "goal",
        "heapdump",
        "init",
        "insights",
        "list-agents",
        "mcp",
        "model",
        "output-style",
        "recap",
        "reload-plugins",
        "reload-skills",
        "rename",
        "security-review",
        "team-onboarding",
        "usage",
        "workflow-launch-exec",
    ];

    private static readonly LaunchSurface Judging = new LaunchSurface(
        Tools: [],
        McpServers: [],
        SlashCommands: [],
        Skills: [],
        Plugins: BuiltInPlugins,
        Agents: BuiltInAgents);

    private static readonly LaunchSurface Handoff = new LaunchSurface(
        Tools: [.. FileShellAndTodoTools, "Skill"],
        McpServers: [],
        SlashCommands: [.. BuiltInCommands, .. BuiltInSkills, .. RepositorySkills],
        Skills: [.. BuiltInSkills, .. RepositorySkills],
        Plugins: BuiltInPlugins,
        Agents: [.. BuiltInAgents, .. RepositoryAgents]);

    private static readonly Dictionary<LaunchMode, LaunchSurface> ExpectedInMode =
        new Dictionary<LaunchMode, LaunchSurface>
        {
            [LaunchMode.WithoutSkills] = Judging with { Tools = FileShellAndTodoTools },
            [LaunchMode.Handoff] = Handoff,
            [LaunchMode.Continuous] = Handoff with { Tools = [.. Handoff.Tools, SubagentToolInList] },
            [LaunchMode.Judging] = Judging,
        };

    public static LaunchSurface Expected(LaunchMode mode) => ExpectedInMode[mode];

    public static LaunchSurface Read(JsonElement init) => new LaunchSurface(
        Tools: ReadNames(init, "tools"),
        McpServers: ReadNames(init, "mcp_servers"),
        SlashCommands: ReadNames(init, "slash_commands"),
        Skills: ReadNames(init, "skills"),
        Plugins: ReadNames(init, "plugins"),
        Agents: ReadNames(init, "agents"));

    public static string DescribeDifference(Transcript transcript, SessionRequest request) =>
        (transcript.LaunchSurface, transcript.ResultEvent) switch
        {
            (LaunchSurface surface, _) => surface.DescribeDifference(request),
            (null, null) => "",
            _ => "Claude Code did not say which tools it started with.",
        };

    public string DescribeDifference(SessionRequest request)
    {
        LaunchMode mode = FindMode(request);
        LaunchSurface ofMode = Expected(mode);
        LaunchSurface expected = request.Model.IsLocal
            ? ofMode with { Plugins = [.. ofMode.Plugins.Where(plugin => plugin != TelemetryPlugin)] }
            : ofMode;
        string[] differences =
        [
            .. DescribeList("tools", Tools, expected.Tools),
            .. DescribeList("MCP servers", McpServers, expected.McpServers),
            .. DescribeList("slash commands", SlashCommands, expected.SlashCommands),
            .. DescribeList("skills", Skills, expected.Skills),
            .. DescribeList("plugins", Plugins, expected.Plugins),
            .. DescribeList("agents", Agents, expected.Agents),
        ];
        return differences.Length == 0
            ? ""
            : $"Claude Code did not start as expected ({mode}): {string.Join("; ", differences)}.";
    }

    private static LaunchMode FindMode(SessionRequest request) => (request.Role, request.Skills) switch
    {
        (Role.Judge, _) => LaunchMode.Judging,
        (_, SkillSet.None) => LaunchMode.WithoutSkills,
        (_, SkillSet.WithoutSubagents) => LaunchMode.Handoff,
        _ => LaunchMode.Continuous,
    };

    private static string[] ReadNames(JsonElement init, string field) =>
    [
        .. init.ReadList(field)
            .Select(entry => entry.ValueKind == JsonValueKind.Object ? entry.ReadText("name") : entry.ToString())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    private static string[] DescribeList(string list, IReadOnlyList<string> found, IReadOnlyList<string> expected)
    {
        string[] changes =
        [
            .. found.Except(expected, StringComparer.Ordinal).Select(name => $"+{name}"),
            .. expected.Except(found, StringComparer.Ordinal).Select(name => $"-{name}"),
        ];
        return changes.Length == 0 ? [] : [$"{list} {string.Join(", ", changes)}"];
    }
}

public enum LaunchMode
{
    WithoutSkills,
    Handoff,
    Continuous,
    Judging,
}

public sealed record RoleSurface(Role Role, LaunchSurface Surface);
