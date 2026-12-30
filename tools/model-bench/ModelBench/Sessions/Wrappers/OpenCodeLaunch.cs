using System.Text.Json;
using System.Text.Json.Nodes;
using ModelBench.Local;

namespace ModelBench.Sessions.Wrappers;

public sealed class OpenCodeLaunch : HomeFolderLaunch
{
    private const string On = "1";

    private const string ConfigFile = "opencode.json";

    private const int MostOutputTokens = 16_384;

    private const int MostServerErrorsInARow = 5;

    public override string Program => "opencode";

    public override RequestCap LimitRequests(SessionRequest request) =>
        new AtMost(request.TurnsLeft) { ErrorsInARow = MostServerErrorsInARow };

    protected override WrapperStart Start(SessionRequest request, string homeInside) => new WrapperStart(
        Arguments:
        [
            "run",
            "--format", "json",
            "--auto",
            "--title", Provider,
            "-m", $"{Provider}/{request.Model.Name}",
        ],
        Variables: new Dictionary<string, string>
        {
            ["OPENCODE_CONFIG"] = $"{homeInside}/{ConfigFile}",
            ["OPENCODE_DISABLE_AUTOUPDATE"] = On,
            ["OPENCODE_DISABLE_MODELS_FETCH"] = On,
            ["OPENCODE_DISABLE_LSP_DOWNLOAD"] = On,
            ["OPENCODE_DISABLE_DEFAULT_PLUGINS"] = On,
            ["OPENCODE_DISABLE_CLAUDE_CODE"] = On,
        },
        Files: [new HomeFile(ConfigFile, DescribeConfig(request))]);

    protected override WrapperReply ReadReply(string output)
    {
        JsonElement[] events = [.. JsonReading.ReadObjects(output)];
        JsonElement last = events.LastOrDefault();
        JsonElement lastStep = events.LastOrDefault(entry => entry.ReadText("type") == "step_finish");
        bool hasEndedAStep = lastStep.Find("part").ReadText("reason") == "stop";
        JsonElement text = events.LastOrDefault(entry => entry.ReadText("type") == "text");
        JsonElement error = events.LastOrDefault(entry => entry.ReadText("type") == "error").Find("error");
        return new WrapperReply(
            SessionId: last.ReadText("sessionID"),
            FinalText: hasEndedAStep ? text.Find("part").ReadText("text") : null,
            Error: error.Find("data").ReadText("message"));
    }

    private static string DescribeConfig(SessionRequest request)
    {
        JsonObject model = new JsonObject
        {
            ["limit"] = new JsonObject { ["context"] = request.ContextSize, ["output"] = MostOutputTokens },
        };
        JsonObject provider = new JsonObject
        {
            ["npm"] = "@ai-sdk/anthropic",
            ["options"] = new JsonObject
            {
                ["baseURL"] = SandboxEnvironment.ProxyAddressV1,
                ["apiKey"] = SandboxEnvironment.ApiKey,
            },
            ["models"] = new JsonObject { [request.Model.Name] = model },
        };
        return new JsonObject
        {
            ["provider"] = new JsonObject { [Provider] = provider },
            ["small_model"] = $"{Provider}/{request.Model.Name}",
            ["autoupdate"] = false,
            ["tools"] = new JsonObject
            {
                ["webfetch"] = false,
                ["websearch"] = false,
                ["task"] = false,
                ["skill"] = false,
            },
        }.ToJsonString();
    }
}
