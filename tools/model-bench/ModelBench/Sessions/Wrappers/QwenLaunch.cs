using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModelBench.Sessions.Wrappers;

public sealed class QwenLaunch : HomeFolderLaunch
{
    private const string SettingsFolder = ".qwen";

    // Tools for subagents, the web, skills, memory, schedules, worktrees and other sessions.
    private static readonly string[] ExcludedTools =
    [
        "agent",
        "skill",
        "web_fetch",
        "cron_create",
        "cron_delete",
        "cron_list",
        "enter_worktree",
        "exit_worktree",
        "loop_wakeup",
        "manage_memory",
        "search_memory",
        "read_mcp_resource",
        "send_message",
        "list_agents",
        "task_stop",
        "record_artifact",
        "report_findings",
    ];

    public override string Program => "qwen";

    protected override WrapperStart Start(SessionRequest request, string home) => new WrapperStart(
        Arguments:
        [
            "--auth-type", "openai-responses",
            "--openai-base-url", $"{SandboxEnvironment.ProxyAddress}/v1",
            "-m", request.Model.Name,
            "--approval-mode", "yolo",
            "-o", "json",
            "--exclude-tools", string.Join(',', ExcludedTools),
        ],
        Variables: new Dictionary<string, string>
        {
            ["QWEN_HOME"] = $"{home}/{SettingsFolder}",
            ["OPENAI_API_KEY"] = SandboxEnvironment.ApiKey,
            ["QWEN_CODE_MODELS_DEV"] = "off",
            ["QWEN_USAGE_STATISTICS_ENABLED"] = "false",
            ["QWEN_CODE_SUPPRESS_YOLO_WARNING"] = "1",
        },
        Files: [new HomeFile($"{SettingsFolder}/settings.json", DescribeSettings(request))]);

    // The output is one list of messages, which ends with the result.
    protected override WrapperReply ReadReply(string output)
    {
        JsonElement messages = JsonReading.ReadValue(output);
        JsonElement result = messages.ValueKind == JsonValueKind.Array
            ? messages.EnumerateArray().LastOrDefault(message => message.ReadText("type") == "result")
            : default;
        bool hasSucceeded = result.Find("is_error").ValueKind == JsonValueKind.False;
        return new WrapperReply(
            SessionId: result.ReadText("session_id"),
            FinalText: hasSucceeded ? result.ReadText("result") : null,
            Error: result.Find("error").ReadText("message"));
    }

    private static string DescribeSettings(SessionRequest request) => new JsonObject
    {
        ["memory"] = new JsonObject
        {
            ["enableManagedAutoMemory"] = false,
            ["enableManagedAutoDream"] = false,
            ["enableAutoSkill"] = false,
        },
        ["general"] = new JsonObject { ["enableAutoUpdate"] = false },
        ["model"] = new JsonObject
        {
            ["generationConfig"] = new JsonObject { ["contextWindowSize"] = request.ContextSize },
        },
    }.ToJsonString();
}
