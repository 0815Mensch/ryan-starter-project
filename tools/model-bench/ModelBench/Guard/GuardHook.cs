using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public static class GuardHook
{
    public const string Option = "--guard";

    public const string ScopeFileName = "scope.json";

    public const string LogFileName = "guard.jsonl";

    private const string HookEvent = "PreToolUse";

    private const string CommandField = "command";

    private const string LeftToClaudeCode = "";

    private const int Answered = 0;

    private const int Blocked = 2; // Claude Code refuses the call on this exit code only.

    private static readonly string[] GuardedTools = Enum.GetNames<SessionTool>();

    private static readonly SearchValues<char> Wildcards = SearchValues.Create("*?[{");

    public static GuardFiles WriteSettings(string folder, ShellScope scope)
    {
        string scopeFile = Path.Combine(folder, ScopeFileName);
        GuardFiles files = new GuardFiles(
            SettingsFile: Path.Combine(folder, "settings.json"),
            LogFile: Path.Combine(folder, LogFileName));
        File.WriteAllText(scopeFile, JsonSerializer.Serialize(scope));
        File.WriteAllText(files.SettingsFile, FormatSettings(scopeFile: scopeFile, files.LogFile, scope.Wrapper));
        return files;
    }

    public static int Run(string scopeFile, string logFile)
    {
        try
        {
            using StreamReader input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
            JsonElement request = JsonElement.Parse(input.ReadToEnd());
            ToolCall call = new ToolCall(
                Id: ReadRequired(request, "tool_use_id"),
                Name: ReadRequired(request, "tool_name"),
                Input: request.GetProperty("tool_input"));
            ShellScope scope = JsonSerializer.Deserialize<ShellScope>(File.ReadAllText(scopeFile))
                ?? throw new JsonException("The scope is empty.");
            ShellPlace place = new ShellPlace(scope, ReadCurrentFolder(request, scope));
            string outputFolder = LocateSessionOutput(
                transcriptFile: request.ReadText("transcript_path"),
                copy: scope.Copy);
            IReadOnlyList<string> outsidePaths = FindOutsidePaths(call, place, outputFolder);
            GuardLog.AppendCall(logFile, new GuardedCall(call, outputFolder, outsidePaths));
            Console.Out.Write(Answer(call, outsidePaths, place));
            return Answered;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"The guard failed: {exception.Message}");
            return Blocked;
        }
    }

    public static IReadOnlyList<string> FindUnguarded(Transcript transcript, string logFile)
    {
        IEnumerable<string> guarded = GuardLog.ReadCalls(logFile).Select(entry => entry.Call.Id);
        IEnumerable<string> started = transcript.ToolResults
            .Where(result => !result.Text.StartsWith(ToolResult.NotTaken, StringComparison.Ordinal))
            .Select(result => result.CallId);
        IEnumerable<string> calls =
            transcript.ToolCalls.Where(call => GuardedTools.Contains(call.Name)).Select(call => call.Id);
        return [.. calls.Intersect(started).Except(guarded)];
    }

    public static OutsideCalls FindOutsideCalls(
        Transcript transcript,
        string logFile,
        string workFolder,
        ShellWrapper wrapper)
    {
        IReadOnlyList<GuardedCall> guarded = GuardLog.ReadCalls(logFile);
        PathScope scope = new PathScope(
            WorkFolder: workFolder,
            SessionOutputFolder: guarded.Select(call => call.SessionOutputFolder).LastOrDefault(""),
            IsShellClosedIn: wrapper.IsSandbox);

        IEnumerable<string> judged = guarded.Select(call => call.Call.Id);
        IEnumerable<ToolCall> others = transcript.ToolCalls.ExceptBy(judged, call => call.Id);
        (string Id, string Path)[] outside =
        [
            .. guarded.SelectMany(call => call.OutsidePaths.Select(path => (call.Call.Id, path))),
            .. others.SelectMany(call => OutsidePaths.FindInCalls([call], scope).Select(path => (call.Id, path))),
        ];
        HashSet<string> ran = transcript.ToolResults
            .Where(result => !result.DidNotRun)
            .Select(result => result.CallId)
            .ToHashSet(StringComparer.Ordinal);
        ILookup<bool, string> paths = outside.ToLookup(call => ran.Contains(call.Id), call => call.Path);
        return new OutsideCalls(
            Stopped: [.. paths[false].Distinct(StringComparer.Ordinal)],
            GotThrough: [.. paths[true].Distinct(StringComparer.Ordinal)]);
    }

    private static string ReadCurrentFolder(JsonElement request, ShellScope scope)
    {
        string folder = request.ReadText("cwd");
        return folder.Length > 0 ? folder : scope.Copy;
    }

    private static IReadOnlyList<string> FindOutsidePaths(ToolCall call, ShellPlace place, string outputFolder) =>
        OutsidePaths.FindInCalls(
            [call],
            new PathScope(
                WorkFolder: place.Scope.WorkFolder,
                SessionOutputFolder: outputFolder,
                IsShellClosedIn: place.Scope.Wrapper.IsSandbox)
            {
                ShellFolder = place.Folder,
            });

    private static string FormatSettings(string scopeFile, string logFile, ShellWrapper wrapper)
    {
        string[] files = [typeof(GuardHook).Assembly.Location, scopeFile, logFile];
        string[] quoted = [.. files.Select(file => $"\"{file.Replace('\\', '/')}\"")];
        object hook = new
        {
            type = "command",
            command = $"dotnet {quoted[0]} {Option} {quoted[1]} {quoted[2]}",
            onFailure = "block",
        };
        return JsonSerializer.Serialize(new
        {
            hooks = new Dictionary<string, object[]>
            {
                [HookEvent] = [new { matcher = string.Join('|', GuardedTools), hooks = new[] { hook } }],
            },
            disableSkillShellExecution = wrapper.IsSandbox, // Those commands would run outside, past this hook.
        });
    }

    private static string LocateSessionOutput(string transcriptFile, string copy) =>
        transcriptFile.Length == 0
            ? ""
            : ShellPath.ResolveFullPath(
                path: Path.Combine(Path.ChangeExtension(transcriptFile, extension: null), "tool-results"),
                copy: copy);

    private static string Answer(ToolCall call, IReadOnlyList<string> outsidePaths, ShellPlace place)
    {
        ShellScope scope = place.Scope;
        ShellDecision byPath = outsidePaths.Count == 0
            ? new Allowed()
            : new Refused($"Outside your folder: {string.Join(", ", outsidePaths)}. Stay in {scope.WorkFolder}.");
        return (call.Name, byPath) switch
        {
            (nameof(SessionTool.Bash), _) =>
                AnswerCommand(call, JudgeCommand(call, byPath, place), scope.Wrapper),
            (_, Refused) => FormatAnswer(CreateAnswer(byPath)),
            (nameof(SessionTool.Write) or nameof(SessionTool.Edit), _)
                when WritablePaths.JudgeWrite(call.Input.ReadText("file_path"), place) is Refused refused =>
                FormatAnswer(CreateAnswer(refused)),
            _ => AnswerFileTool(call, place),
        };
    }

    private static string AnswerFileTool(ToolCall call, ShellPlace place)
    {
        string target = ReadTarget(call);
        return target.Length > 0 && WritablePaths.IsAtOrBelowTemporaryFolder(target, place)
            ? FormatAnswer(CreateAnswer(new Allowed()))
            : LeftToClaudeCode;
    }

    private static string ReadTarget(ToolCall call) => call.Name switch
    {
        nameof(SessionTool.Grep) => call.Input.ReadText("path"),
        nameof(SessionTool.Glob) when call.Input.ReadText("path") is { Length: > 0 } folder => folder,
        nameof(SessionTool.Glob) => FindFixedFolder(call.Input.ReadText("pattern")),
        _ => call.Input.ReadText("file_path"),
    };

    private static string FindFixedFolder(string pattern)
    {
        if (!Path.IsPathFullyQualified(pattern))
        {
            return "";
        }

        int wildcard = pattern.AsSpan().IndexOfAny(Wildcards);
        return Path.GetDirectoryName(wildcard < 0 ? pattern : pattern[..wildcard]) ?? "";
    }

    private static ShellDecision JudgeCommand(ToolCall call, ShellDecision byPath, ShellPlace place) =>
        ShellRules.Judge(ReadRequired(call.Input, CommandField), place.Scope, place.Folder) is Refused refused
            ? refused
            : byPath;

    private static string AnswerCommand(ToolCall call, ShellDecision decision, ShellWrapper wrapper)
    {
        JsonObject answer = CreateAnswer(decision);
        if (decision is Allowed)
        {
            JsonObject input = JsonObject.Create(call.Input) ?? throw new JsonException("The input is empty.");
            input[CommandField] = wrapper.Wrap(ReadRequired(call.Input, CommandField));
            answer["updatedInput"] = input;
        }

        return FormatAnswer(answer);
    }

    private static string ReadRequired(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new JsonException($"{name} is empty.");

    private static JsonObject CreateAnswer(ShellDecision decision) =>
        new JsonObject
        {
            ["hookEventName"] = HookEvent,
            ["permissionDecision"] = decision.Permission,
            ["permissionDecisionReason"] = decision.Why,
        };

    private static string FormatAnswer(JsonObject answer) =>
        new JsonObject { ["hookSpecificOutput"] = answer }.ToJsonString();
}

public sealed record GuardFiles(string SettingsFile, string LogFile);

public sealed record OutsideCalls(IReadOnlyList<string> Stopped, IReadOnlyList<string> GotThrough);
