using System.Globalization;
using System.Text.Json;

namespace ModelBench.Sessions.Wrappers;

public sealed class GooseLaunch : HomeFolderLaunch
{
    private const string SessionName = "bench";

    public override string Program => "goose-binary-linux-x64";

    protected override WrapperStart Start(SessionRequest request, string homeInside) => new WrapperStart(
        Arguments:
        [
            "run",
            "-q",
            "-n", SessionName,
            "--no-profile",
            "--with-builtin", "developer",
            "--provider", "openai",
            "--model", request.Model.Name,
            "--output-format", "json",
            "-i", "-",
        ],
        Variables: new Dictionary<string, string>
        {
            ["GOOSE_PATH_ROOT"] = $"{homeInside}/goose",
            ["OPENAI_HOST"] = SandboxEnvironment.ProxyAddress,
            ["OPENAI_BASE_PATH"] = "v1/responses",
            ["OPENAI_API_KEY"] = SandboxEnvironment.ApiKey,
            ["GOOSE_MODE"] = "auto",
            ["GOOSE_DISABLE_KEYRING"] = "1",
            ["GOOSE_TELEMETRY_ENABLED"] = "false",
            ["GOOSE_DISABLE_SESSION_NAMING"] = "true",
            ["GOOSE_CONTEXT_LIMIT"] = request.ContextSize.ToString(CultureInfo.InvariantCulture),
        },
        Files: []);

    protected override WrapperReply ReadReply(string output)
    {
        JsonElement session = JsonReading.ReadValue(output);
        bool hasCompleted = session.Find("metadata").ReadText("status") == "completed";
        JsonElement answer = session.ReadList("messages")
            .LastOrDefault(message => message.ReadText("role") == "assistant");
        bool hasAnswered = hasCompleted && answer.ValueKind == JsonValueKind.Object;
        return new WrapperReply(
            SessionId: SessionName,
            FinalText: hasAnswered ? answer.JoinContent("text", "text") : null,
            Error: answer.JoinContent("error", "message"));
    }
}
