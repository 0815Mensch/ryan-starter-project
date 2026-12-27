using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public static class OutsidePaths
{
    private static readonly Dictionary<string, Func<JsonElement, GivenPath, IEnumerable<GivenPath>>> Readers =
        new Dictionary<string, Func<JsonElement, GivenPath, IEnumerable<GivenPath>>>(StringComparer.Ordinal)
        {
            [nameof(SessionTool.Bash)] = (input, copy) => CommandPaths.Read(input.ReadText("command"), copy),
            [nameof(SessionTool.Read)] = ReadFile,
            [nameof(SessionTool.Edit)] = ReadFile,
            [nameof(SessionTool.Write)] = ReadFile,
            [nameof(SessionTool.Glob)] = ReadGlob,
            [nameof(SessionTool.Grep)] = (input, copy) => [copy with { Text = input.ReadText("path") }],
        };

    public static IReadOnlyList<string> Find(IReadOnlyList<ToolCall> calls, PathScope scope) =>
        [.. calls.SelectMany(call => FindInCall(call, scope)).Distinct(StringComparer.Ordinal)];

    private static IEnumerable<string> FindInCall(ToolCall call, PathScope scope)
    {
        GivenPath copy = new GivenPath(
            Text: "",
            Folder: Workspace.LocateCopyFolder(scope.WorkFolder),
            WorkFolder: scope.WorkFolder);
        return Readers.TryGetValue(call.Name, out Func<JsonElement, GivenPath, IEnumerable<GivenPath>>? read)
            ? read(call.Input, copy)
                .Where(path => path.IsOutside(scope))
                .Select(path => $"{call.Name}: {path.Text}")
            : [];
    }

    private static IEnumerable<GivenPath> ReadFile(JsonElement input, GivenPath copy) =>
        [copy with { Text = input.ReadText("file_path") }];

    private static IEnumerable<GivenPath> ReadGlob(JsonElement input, GivenPath copy)
    {
        GivenPath folder = copy with { Text = input.ReadText("path") };
        return [folder, copy with { Text = input.ReadText("pattern"), Folder = folder.Locate() }];
    }
}

public sealed record PathScope(string WorkFolder, string SessionOutputFolder);
