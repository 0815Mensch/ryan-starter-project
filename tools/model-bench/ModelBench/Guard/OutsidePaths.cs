using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public static class OutsidePaths
{
    private static readonly Dictionary<string, Func<JsonElement, GivenPath, IEnumerable<GivenPath>>> Readers =
        new Dictionary<string, Func<JsonElement, GivenPath, IEnumerable<GivenPath>>>(StringComparer.Ordinal)
        {
            [nameof(SessionTool.Bash)] = (input, copy) => CommandPaths.ReadPaths(input.ReadText("command"), copy),
            [nameof(SessionTool.Read)] = (input, copy) => ReadFile(input, copy with { IsReadOnly = true }),
            [nameof(SessionTool.Edit)] = ReadFile,
            [nameof(SessionTool.Write)] = ReadFile,
            [nameof(SessionTool.Glob)] = (input, copy) => ReadGlob(input, copy with { IsReadOnly = true }),
            [nameof(SessionTool.Grep)] = (input, copy) =>
                [copy with { Text = input.ReadText("path"), IsReadOnly = true }],
        };

    public static IReadOnlyList<string> FindInCalls(IReadOnlyList<ToolCall> calls, PathScope scope) =>
    [
        .. calls
            .Where(call => !IsClosedIn(call, scope))
            .SelectMany(call => FindInCall(call, scope))
            .Distinct(StringComparer.Ordinal),
    ];

    private static bool IsClosedIn(ToolCall call, PathScope scope) =>
        scope.IsShellClosedIn && call.Name == nameof(SessionTool.Bash);

    private static IEnumerable<string> FindInCall(ToolCall call, PathScope scope)
    {
        GivenPath copy = new GivenPath(
            Text: "",
            Folder: scope.CurrentFolder,
            Scope: scope);
        return Readers.TryGetValue(call.Name, out Func<JsonElement, GivenPath, IEnumerable<GivenPath>>? read)
            ? read(call.Input, copy)
                .Where(path => path.IsOutside())
                .Select(path => $"{call.Name}: {path.Text}")
            : [];
    }

    private static IEnumerable<GivenPath> ReadFile(JsonElement input, GivenPath copy) =>
        [copy with { Text = input.ReadText("file_path") }];

    private static IEnumerable<GivenPath> ReadGlob(JsonElement input, GivenPath copy)
    {
        GivenPath folder = copy with { Text = input.ReadText("path") };
        GivenPath pattern = copy with { Text = input.ReadText("pattern") };
        return [folder, .. folder.ListFolders().Select(entered => pattern with { Folder = entered })];
    }
}

public sealed record PathScope(string WorkFolder, string SessionOutputFolder, bool IsShellClosedIn)
{
    public string ShellFolder { get; init; } = "";

    public string CurrentFolder =>
        ShellFolder.Length > 0 ? ShellFolder : Workspace.LocateCopyFolder(WorkFolder);
}
