using System.Text.Json;

namespace ModelBench;

public sealed record ToolCall(string Name, JsonElement Input);
