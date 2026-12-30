using System.Text.Json;
using System.Text.Json.Nodes;
using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class MockLaunch
{
    public const string TelemetryPlugin = "cc-plugin-telemetry";

    public static ProcessOutcome NameMissingLists(SessionRequest request, ProcessOutcome outcome)
    {
        LaunchMode mode = FindMode(request);
        LaunchSurface surface = request.Model.IsLocal ? ExpectInSandbox(mode) : Expect(mode);
        return outcome with { Output = NameMissingLists(outcome.Output, surface) };
    }

    public static SandboxRun NameMissingLists(ProcessRequest command, SandboxRun run) =>
        run is Ran ran
            ? new Ran(ran.Outcome with
            {
                Output = NameMissingLists(ran.Outcome.Output, ExpectInSandbox(FindMode(command))),
            })
            : run;

    public static string NameMissingLists(string output, LaunchSurface surface) =>
        string.Join('\n', output.Split('\n').Select(line => NameListsOfLine(line, surface)));

    public static LaunchSurface Expect(LaunchMode mode) => LaunchSurface.Expected(mode);

    public static LaunchSurface ExpectInSandbox(LaunchMode mode)
    {
        LaunchSurface surface = Expect(mode);
        return surface with { Plugins = [.. surface.Plugins.Where(plugin => plugin != TelemetryPlugin)] };
    }

    public static string FormatInit(LaunchSurface surface) =>
        NameMissingLists("""{"type":"system","subtype":"init","session_id":"shelf","model":"haiku"}""", surface);

    public static string FormatDifferingInit(LaunchSurface expected) =>
        FormatInit(expected with { Agents = [.. expected.Agents, "web-fetch"] });

    private static string NameListsOfLine(string line, LaunchSurface surface)
    {
        if (!line.Contains("\"subtype\":\"init\"", StringComparison.Ordinal)
            || JsonNode.Parse(line) is not JsonObject init
            || init.ContainsKey("agents"))
        {
            return line;
        }

        init["tools"] = JsonSerializer.SerializeToNode(surface.Tools);
        init["mcp_servers"] = JsonSerializer.SerializeToNode(surface.McpServers.Select(name => new { name }));
        init["slash_commands"] = JsonSerializer.SerializeToNode(surface.SlashCommands);
        init["skills"] = JsonSerializer.SerializeToNode(surface.Skills);
        init["plugins"] = JsonSerializer.SerializeToNode(surface.Plugins.Select(name => new { name }));
        init["agents"] = JsonSerializer.SerializeToNode(surface.Agents);
        return init.ToJsonString();
    }

    private static LaunchMode FindMode(SessionRequest request) => request switch
    {
        { Role: Role.Judge } => LaunchMode.Judging,
        { Skills: SkillSet.None } => LaunchMode.WithoutSkills,
        { Skills: SkillSet.WithoutSubagents } => LaunchMode.Handoff,
        _ => LaunchMode.Continuous,
    };

    private static LaunchMode FindMode(ProcessRequest command)
    {
        string arguments = string.Join(' ', command.Arguments);
        return (arguments.Contains("Skill", StringComparison.Ordinal), arguments.Contains("Agent")) switch
        {
            (false, _) => LaunchMode.WithoutSkills,
            (true, false) => LaunchMode.Handoff,
            _ => LaunchMode.Continuous,
        };
    }
}
