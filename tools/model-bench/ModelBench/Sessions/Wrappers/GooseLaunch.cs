using System.Globalization;
using System.Text.Json;

namespace ModelBench.Sessions.Wrappers;

public sealed class GooseLaunch : HomeFolderLaunch
{
    private const string SessionName = "bench";

    public override string Program => "goose-binary-linux-x64";

    protected override WrapperStart Start(SessionRequest request, string home) => new WrapperStart(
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
            ["GOOSE_PATH_ROOT"] = $"{home}/goose",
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

    // The output is one object. Its session is the one named at the start.
    protected override WrapperReply ReadReply(string output)
    {
        JsonElement session = JsonReading.ReadValue(output);
        bool hasCompleted = session.Find("metadata").ReadText("status") == "completed";
        JsonElement answer = session.ReadList("messages")
            .LastOrDefault(message => message.ReadText("role") == "assistant");
        return new WrapperReply(
            SessionId: SessionName,
            FinalText: hasCompleted && answer.ValueKind == JsonValueKind.Object ? Join(answer, "text", "text") : null,
            Error: Join(answer, "error", "message"));
    }

    private static string Join(JsonElement message, string type, string field) => string.Concat(
        message.ReadList("content")
            .Where(part => part.ReadText("type") == type)
            .Select(part => part.ReadText(field)));
}
