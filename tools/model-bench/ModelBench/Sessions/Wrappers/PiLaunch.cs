using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModelBench.Sessions.Wrappers;

public sealed class PiLaunch : HomeFolderLaunch
{
    private const string ModelsFile = "models.json";

    public override string Program => "pi";

    protected override WrapperStart Start(SessionRequest request, string homeInside) => new WrapperStart(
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
        Variables: new Dictionary<string, string> { ["PI_CODING_AGENT_DIR"] = homeInside, ["PI_OFFLINE"] = "1" },
        Files: [new HomeFile(ModelsFile, DescribeModels(request))]);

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
        return new WrapperReply(
            SessionId: session.ReadText("id"),
            FinalText: hasSettled ? answer.JoinContent("text", "text") : null,
            Error: hasFailed ? answer.ReadText("errorMessage") : "");
    }

    private static string DescribeModels(SessionRequest request)
    {
        JsonObject model = new JsonObject { ["id"] = request.Model.Name, ["contextWindow"] = request.ContextSize };
        JsonObject provider = new JsonObject
        {
            ["baseUrl"] = SandboxEnvironment.ProxyAddress,
            ["api"] = "anthropic-messages",
            ["apiKey"] = SandboxEnvironment.ApiKey,
            ["models"] = new JsonArray(model),
        };
        return new JsonObject
        {
            ["providers"] = new JsonObject { [Provider] = provider },
        }.ToJsonString();
    }
}
