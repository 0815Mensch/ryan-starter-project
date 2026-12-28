using System.Text;
using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public static class GuardLog
{
    private const string CallId = "tool_use_id";

    private const string OutsidePathList = "outside_paths";

    private const string OutputFolder = "session_output_folder";

    private static readonly TimeSpan LogWait = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan LogRetryPause = TimeSpan.FromMilliseconds(10);

    public static void AppendCall(string logFile, GuardedCall guarded)
    {
        string line = JsonSerializer.Serialize(new Dictionary<string, JsonElement>
        {
            [CallId] = JsonSerializer.SerializeToElement(guarded.Call.Id),
            ["tool_name"] = JsonSerializer.SerializeToElement(guarded.Call.Name),
            ["tool_input"] = guarded.Call.Input,
            [OutputFolder] = JsonSerializer.SerializeToElement(guarded.SessionOutputFolder),
            [OutsidePathList] = JsonSerializer.SerializeToElement(guarded.OutsidePaths),
        });
        using FileStream log = OpenAlone(logFile);
        log.Write(Encoding.UTF8.GetBytes(line + "\n"));
    }

    public static IReadOnlyList<GuardedCall> ReadCalls(string logFile) =>
        File.Exists(logFile) ? [.. File.ReadLines(logFile).Select(ReadLine)] : [];

    private static GuardedCall ReadLine(string line)
    {
        JsonElement entry = JsonElement.Parse(line);
        return new GuardedCall(
            Call: new ToolCall(
                Id: entry.ReadText(CallId),
                Name: entry.ReadText("tool_name"),
                Input: entry.Find("tool_input")),
            SessionOutputFolder: entry.ReadText(OutputFolder),
            OutsidePaths: [.. entry.ReadList(OutsidePathList).Select(path => path.ToString())]);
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
                Thread.Sleep(LogRetryPause);
            }
        }
    }
}

public sealed record GuardedCall(ToolCall Call, string SessionOutputFolder, IReadOnlyList<string> OutsidePaths);
