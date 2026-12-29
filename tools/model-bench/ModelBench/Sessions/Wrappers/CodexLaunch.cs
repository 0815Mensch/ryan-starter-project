using System.Text.Json;
using ModelBench.Sandbox;

namespace ModelBench.Sessions.Wrappers;

public sealed class CodexLaunch : HomeFolderLaunch
{
    private const string ConfigFile = "config.toml";

    private const string Provider = "bench";

    public override string Program => "codex";

    protected override WrapperStart Start(SessionRequest request, string home) => new WrapperStart(
        Arguments:
        [
            "exec",
            "--json",
            "-m", request.Model.Name,
            "-C", DockerSandbox.LocateInside(request.Folder),
            "--skip-git-repo-check",
            "--ephemeral",
            "--ignore-rules",
            "--no-subagents",
            "--web-search", "disabled",
            "--dangerously-bypass-approvals-and-sandbox",
            "-",
        ],
        Variables: new Dictionary<string, string> { ["CODEX_HOME"] = home },
        Files: [new HomeFile(ConfigFile, DescribeConfig(request))]);

    protected override WrapperReply ReadReply(string output)
    {
        JsonElement[] events = [.. JsonReading.ReadObjects(output)];
        JsonElement thread = Array.Find(events, entry => entry.ReadText("type") == "thread.started");
        bool hasEndedATurn = Array.Exists(events, entry => entry.ReadText("type") == "turn.completed");
        JsonElement answer = events
            .Select(entry => entry.Find("item"))
            .LastOrDefault(item => item.ReadText("type") == "agent_message");
        JsonElement failure = events.LastOrDefault(entry => entry.ReadText("type") == "turn.failed");
        return new WrapperReply(
            SessionId: thread.ReadText("thread_id"),
            FinalText: hasEndedATurn ? answer.ReadText("text") : null,
            Error: failure.Find("error").ReadText("message"));
    }

    private static string DescribeConfig(SessionRequest request) => $"""
        model_provider = "{Provider}"
        model_context_window = {request.ContextSize}

        [model_providers.{Provider}]
        name = "{Provider}"
        base_url = "{SandboxEnvironment.ProxyAddress}/v1"
        wire_api = "responses"

        [skills.bundled]
        enabled = false

        """;
}
