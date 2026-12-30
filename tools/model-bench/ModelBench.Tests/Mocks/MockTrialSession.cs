using System.Text.Json;
using System.Text.Json.Nodes;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed record MockTrialSession
{
    public const string CallResult = "The result of the call.";

    public bool IsCallMade { get; init; } = true;

    public bool IsCallGuarded { get; init; } = true;

    public bool IsCallFailed { get; init; }

    public string End { get; init; } = "completed";

    public List<bool> CopiesWithSkills { get; } = [];

    public MockSessions CreateSessions() => new MockSessions(Work);

    private Finished Work(SessionRequest request)
    {
        CopiesWithSkills.Add(Directory.Exists(Path.Combine(request.Folder, ".claude", "agents")));
        JsonObject input = new JsonObject { ["command"] = OneCallMockModel.Command };
        if (IsCallMade && IsCallGuarded)
        {
            GuardLog.AppendCall(
                Path.Combine(request.SettingsFile, "..", GuardHook.LogFileName),
                new GuardedCall(
                    new ToolCall(OneCallMockModel.CallId, "Bash", JsonSerializer.SerializeToElement(input)),
                    SessionOutputFolder: "",
                    OutsidePaths: []));
        }

        string[] calls = IsCallMade ? [WriteCall(input), WriteResult()] : [];
        return MockSessions.Finish(string.Join(
            '\n',
            ["""{"type":"system","subtype":"init","session_id":"shelf","model":"haiku"}""", .. calls, WriteEnd()]));
    }

    private static string WriteCall(JsonObject input) => WriteMessage(
        "assistant",
        new JsonObject
        {
            ["type"] = "tool_use",
            ["id"] = OneCallMockModel.CallId,
            ["name"] = "Bash",
            ["input"] = input.DeepClone(),
        });

    private static string WriteMessage(string role, JsonObject block) => new JsonObject
    {
        ["type"] = role,
        ["message"] = new JsonObject { ["id"] = $"msg_{role}", ["content"] = new JsonArray(block) },
    }.ToJsonString();

    private string WriteResult() => WriteMessage(
        "user",
        new JsonObject
        {
            ["type"] = "tool_result",
            ["tool_use_id"] = OneCallMockModel.CallId,
            ["content"] = CallResult,
            ["is_error"] = IsCallFailed,
        });

    private string WriteEnd() => new JsonObject
    {
        ["type"] = "result",
        ["terminal_reason"] = End,
        ["is_error"] = false,
        ["result"] = "ok",
    }.ToJsonString();
}
