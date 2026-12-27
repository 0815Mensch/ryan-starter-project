using System.Text;
using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public static class GuardHook
{
    public const string Option = "--guard";

    private const string GuardedTool = "Bash";

    private const string HookEvent = "PreToolUse";

    private const string CallId = "tool_use_id";

    private const string InvalidCall = "<tool_use_error>InputValidationError";

    private const int Answered = 0;

    private const int Blocked = 2; // Claude Code refuses the call on this exit code only.

    private static readonly TimeSpan LogWait = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan LogRetryPause = TimeSpan.FromMilliseconds(10);

    public static GuardFiles WriteSettings(string folder, ShellScope scope)
    {
        string scopeFile = Path.Combine(folder, "scope.json");
        GuardFiles files = new GuardFiles(
            SettingsFile: Path.Combine(folder, "settings.json"),
            LogFile: Path.Combine(folder, "guard.jsonl"));
        File.WriteAllText(scopeFile, JsonSerializer.Serialize(scope));
        File.WriteAllText(files.SettingsFile, FormatSettings(scopeFile: scopeFile, logFile: files.LogFile));
        return files;
    }

    public static int Run(string scopeFile, string logFile)
    {
        try
        {
            using StreamReader input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
            JsonElement call = JsonElement.Parse(input.ReadToEnd());
            ShellScope scope = JsonSerializer.Deserialize<ShellScope>(File.ReadAllText(scopeFile))
                ?? throw new JsonException("The scope is empty.");
            AppendToLog(logFile, call);
            string command = ReadRequired(call.Find("tool_input"), "command");
            Console.Out.Write(FormatAnswer(ShellRules.Judge(command, scope)));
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
        IEnumerable<string> guarded = File.Exists(logFile)
            ? File.ReadLines(logFile).Select(line => JsonElement.Parse(line).ReadText(CallId))
            : [];
        IEnumerable<string> started = transcript.ToolResults
            .Where(result => !result.Text.StartsWith(InvalidCall, StringComparison.Ordinal))
            .Select(result => result.CallId);
        IEnumerable<string> shellCalls =
            transcript.ToolCalls.Where(call => call.Name == GuardedTool).Select(call => call.Id);
        return [.. shellCalls.Intersect(started).Except(guarded)];
    }

    private static string FormatSettings(string scopeFile, string logFile)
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
                [HookEvent] = [new { matcher = GuardedTool, hooks = new[] { hook } }],
            },
        });
    }

    private static void AppendToLog(string logFile, JsonElement call)
    {
        string line = JsonSerializer.Serialize(new Dictionary<string, JsonElement>
        {
            [CallId] = call.GetProperty(CallId),
            ["tool_name"] = call.GetProperty("tool_name"),
            ["tool_input"] = call.GetProperty("tool_input"),
        });
        using FileStream log = OpenAlone(logFile);
        log.Write(Encoding.UTF8.GetBytes(line + "\n"));
    }

    private static FileStream OpenAlone(string logFile)
    {
        DateTime giveUpAt = DateTime.UtcNow + LogWait;
        while (true)
        {
            try
            {
                return new FileStream(logFile, FileMode.Append, FileAccess.Write, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < giveUpAt)
            {
                Thread.Sleep(LogRetryPause); // The guard of another call at the same time is writing.
            }
        }
    }

    private static string ReadRequired(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new JsonException($"{name} is empty.");

    private static string FormatAnswer(ShellDecision decision) =>
        JsonSerializer.Serialize(new
        {
            hookSpecificOutput = new
            {
                hookEventName = HookEvent,
                permissionDecision = decision.Permission,
                permissionDecisionReason = decision.Why,
            },
        });
}

public sealed record GuardFiles(string SettingsFile, string LogFile);
