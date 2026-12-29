using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModelBench.Sessions.Wrappers;

public sealed class PiLaunch : HomeFolderLaunch
{
    private const string ModelsFile = "models.json";

    private const string Provider = "bench";

    public override string Program => "pi";

    protected override WrapperStart Start(SessionRequest request, string home) => new WrapperStart(
        Arguments:
        [
            "--print",
            "--mode", "json",
            "--provider", Provider,
            "--model", request.Model.Name,
            "--tools", "read,bash,edit,write,grep,find,ls",
            "--no-extensions",
            "--no-skills",
            "--no-context-files",
            "--no-mcp",
            "--no-prompt-templates",
            "--no-themes",
            "--no-session",
        ],
        Variables: new Dictionary<string, string> { ["PI_CODING_AGENT_DIR"] = home, ["PI_OFFLINE"] = "1" },
        Files: [new HomeFile(ModelsFile, DescribeModels(request))]);

    // Pi ends with exit code 0 after an error too: only the last answer says how the session ended.
    protected override WrapperReply ReadReply(string output)
    {
        JsonElement[] events = [.. JsonReading.ReadObjects(output)];
        JsonElement session = Array.Find(events, entry => entry.ReadText("type") == "session");
        bool hasSettled = Array.Exists(events, entry => entry.ReadText("type") == "agent_settled");
        JsonElement answer = events
            .Where(entry => entry.ReadText("type") == "message_end")
            .Select(entry => entry.Find("message"))
            .LastOrDefault(message => message.ReadText("role") == "assistant");
        bool hasFailed = answer.ReadText("stopReason") is "error" or "aborted";
        IEnumerable<string> texts = answer.ReadList("content")
            .Where(part => part.ReadText("type") == "text")
            .Select(part => part.ReadText("text"));
        return new WrapperReply(
            SessionId: session.ReadText("id"),
            FinalText: hasSettled ? string.Concat(texts) : null,
            Error: hasFailed ? answer.ReadText("errorMessage") : "");
    }

    private static string DescribeModels(SessionRequest request)
    {
        JsonObject model = new JsonObject { ["id"] = request.Model.Name, ["contextWindow"] = request.ContextSize };
        JsonObject provider = new JsonObject
        {
            ["baseUrl"] = SandboxEnvironment.ProxyAddress,
            ["api"] = "anthropic-messages",
            ["apiKey"] = "ollama",
            ["models"] = new JsonArray(model),
        };
        return new JsonObject
        {
            ["providers"] = new JsonObject { [Provider] = provider },
        }.ToJsonString();
    }
}
