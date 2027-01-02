using System.Collections.Concurrent;
using System.Globalization;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions.Wrappers;
using ModelBench.Running;

namespace ModelBench.Sessions;

public static class ClaudeCommand
{
    public static readonly IReadOnlyList<string> TemporaryFolderVariables = ["TMPDIR", "TEMP", "TMP"];

    public const string SubagentTool = "Agent";

    public const string TodoTool = "TodoWrite";

    private const string On = "1";

    private const string Off = "0";

    private static readonly string[] ProgramNames =
        OperatingSystem.IsWindows() ? ["claude.exe", "claude.cmd"] : ["claude"];

    private static readonly StringComparer VariableNames =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static ProcessRequest Build(SessionRequest request, IReadOnlyDictionary<string, string> environment)
    {
        IReadOnlyDictionary<string, string> isolated = IsolateEnvironment(request, environment);
        return new ProcessRequest(
            FileName: LocateProgram(isolated),
            Arguments: ListArguments(request, "acceptEdits"),
            Environment: isolated,
            Folder: request.Folder,
            Input: request.Prompt,
            TimeLimit: request.TimeLeft);
    }

    public static IReadOnlyList<string> ListArguments(SessionRequest request, string permissionMode) =>
    [
        "-p",
        "--output-format", "stream-json",
        "--verbose",
        "--model", request.Model.IsLocal ? request.Model.Name : request.ExactModel,
        .. ListOption("--effort", request.Model.IsThinkingSwitch ? "" : request.Model.Level),
        .. ListOption("--max-turns", FormatTurns(request)),
        "--permission-mode", permissionMode,
        "--setting-sources", HasSkills(request) ? "project" : "",
        "--strict-mcp-config",
        .. HasSkills(request) ? Array.Empty<string>() : ["--disable-slash-commands"],
        .. CountsSubagents(request) ? ["--forward-subagent-text"] : Array.Empty<string>(),
        "--tools", ListTools(request),
        .. ListOption("--settings", request.SettingsFile),
        .. ListOption("--resume", request.ResumeId),
    ];

    public static void TurnOffExtras(IDictionary<string, string> environment, SkillSet skills)
    {
        environment[
            skills == SkillSet.None ? "CLAUDE_CODE_DISABLE_CLAUDE_MDS" : "CLAUDE_CODE_DISABLE_BUNDLED_SKILLS"] = On;
        environment["CLAUDE_CODE_DISABLE_AUTO_MEMORY"] = On;
        environment["CLAUDE_CODE_DISABLE_BACKGROUND_TASKS"] = On;
        environment["CLAUDE_CODE_DISABLE_FEATURE_FLAGS"] = On;
        environment["CLAUDE_CODE_DISABLE_FILE_MENTIONS"] = On;
        environment["CLAUDE_CODE_ENABLE_TODO_TOOLS"] = On;
        environment["CLAUDE_CODE_ENABLE_TASKS"] = Off;
    }

    private static Dictionary<string, string> IsolateEnvironment(
        SessionRequest request,
        IReadOnlyDictionary<string, string> environment)
    {
        Dictionary<string, string> isolated =
            new Dictionary<string, string>(PassedVariables.Select(environment), VariableNames);
        foreach (KeyValuePair<string, string> variable in request.ExtraEnvironment)
        {
            isolated[variable.Key] = variable.Value;
        }

        foreach (string name in TemporaryFolderVariables)
        {
            isolated[name] = request.OwnFolder?.Temp ?? request.TempFolder;
        }

        if (request.OwnFolder is OwnFolder own)
        {
            isolated["PATH"] = $"{own.Programs}{Path.PathSeparator}{isolated.GetValueOrDefault("PATH", "")}";
        }

        if (CountsSubagents(request))
        {
            isolated["CLAUDE_CODE_SUBAGENT_MODEL"] = request.ExactModel;
            isolated["CLAUDE_CODE_SUBAGENT_MODEL_FORCE"] = On;
        }

        TurnOffExtras(isolated, request.Skills);
        BuildServers.TurnOff(isolated);
        return isolated;
    }

    private static string LocateProgram(IReadOnlyDictionary<string, string> environment)
    {
        string[] folders = environment
            .GetValueOrDefault("PATH", "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        IEnumerable<string> candidates =
            folders.SelectMany(folder => ProgramNames.Select(name => Path.Combine(folder, name)));
        return candidates.FirstOrDefault(File.Exists, ProgramNames[0]);
    }

    private static string ListTools(SessionRequest request)
    {
        string[] skillTools = request.Skills switch
        {
            SkillSet.Full => ["Skill", SubagentTool],
            SkillSet.WithoutSubagents => ["Skill"],
            _ => [],
        };
        return request.Role == Role.Judge
            ? ""
            : string.Join(',', Enum.GetNames<SessionTool>().Append(TodoTool).Concat(skillTools));
    }

    private static string FormatTurns(SessionRequest request) =>
        HasSkills(request) && request.Model.IsLocal
            ? ""
            : request.TurnsLeft.ToString(CultureInfo.InvariantCulture);

    private static bool HasSkills(SessionRequest request) => request.Skills != SkillSet.None;

    private static bool CountsSubagents(SessionRequest request) =>
        request.Skills == SkillSet.Full && !request.Model.IsLocal;

    private static string[] ListOption(string name, string value) => value.Length == 0 ? [] : [name, value];
}

public enum SessionTool
{
    Bash,
    Read,
    Edit,
    Write,
    Glob,
    Grep,
}

public enum SkillSet
{
    None,
    WithoutSubagents,
    Full,
}

public sealed record SessionRequest(
    string Folder,
    string TempFolder,
    ModelChoice Model,
    string ExactModel,
    Role Role,
    string Prompt,
    string ResumeId,
    int TurnsLeft,
    TimeSpan TimeLeft,
    IReadOnlyDictionary<string, string> ExtraEnvironment,
    string SettingsFile,
    SkillSet Skills)
{
    public int ContextSize { get; init; }

    public string WorkFolder { get; init; } = "";

    public Wrapper Wrapper { get; init; } = Wrapper.ClaudeCode;

    public OwnFolder? OwnFolder { get; init; }
}

public sealed record OwnFolder(string Programs, string Temp);

public record SessionRun(ProcessOutcome Process, Transcript Transcript)
{
    public virtual int Turns => Transcript.Turns;

    public virtual IReadOnlyList<ReviewPass> Reviews => Transcript.Reviews;

    public string LaunchDifference { get; init; } = "";

    public SessionOutcome Outcome => Process switch
    {
        FilledDisk => new ModelFailed(FailReason.DiskFull),
        _ when LaunchDifference.Length > 0 => new Broken(LaunchDifference),
        OverOutputLimit => new ModelFailed(FailReason.OutputLimit),
        _ => OwnOutcome,
    };

    protected virtual SessionOutcome OwnOutcome => SessionOutcome.Of(this);

    public static SessionRun Read(SessionRequest request, ProcessOutcome outcome)
    {
        Transcript transcript =
            Transcript.Read(outcome.Output) with { CountsEveryRequest = request.Skills != SkillSet.None };
        return new SessionRun(outcome, transcript)
        {
            LaunchDifference = LaunchSurface.DescribeDifference(transcript, request),
        };
    }
}

public interface ISessionRunner
{
    Task<SessionRun> RunAsync(SessionRequest request);
}

public sealed class ClaudeSessions(IReadOnlyDictionary<string, string> environment) : ISessionRunner
{
    public async Task<SessionRun> RunAsync(SessionRequest request)
    {
        ProcessRequest command = ClaudeCommand.Build(request, environment);
        ProcessOutcome outcome = await ProcessRunner.RunAsync(command with { IsLastLine = CreateStop(request) });
        return SessionRun.Read(request, outcome);
    }

    private static Func<string, bool> CreateStop(SessionRequest request)
    {
        LaunchWatch launch = new LaunchWatch(request);
        if (request.Skills == SkillSet.None)
        {
            return launch.AddAndCheckDifference;
        }

        RequestCounter requests = new RequestCounter(request.TurnsLeft);
        return line => requests.AddAndCheckCap(line) || launch.AddAndCheckDifference(line);
    }
}

public sealed class ModelIdResolver(IReadOnlyDictionary<string, string> environment)
{
    private static readonly TimeSpan StartLimit = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, Lazy<Task<string>>> _exactModels =
        new ConcurrentDictionary<string, Lazy<Task<string>>>(StringComparer.Ordinal);

    public Task<string> ResolveAsync(ModelChoice model) =>
        _exactModels.GetOrAdd(model.Name, _ => new Lazy<Task<string>>(() => AskAsync(model))).Value;

    private async Task<string> AskAsync(ModelChoice model)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("model-id");
        SessionRequest request = new SessionRequest(
            Folder: folder.Path,
            TempFolder: folder.Path,
            Model: model,
            ExactModel: model.Name,
            Role: Role.Writer,
            Prompt: "Answer only: ok",
            ResumeId: "",
            TurnsLeft: 1,
            TimeLeft: StartLimit,
            ExtraEnvironment: new Dictionary<string, string>(StringComparer.Ordinal),
            SettingsFile: "",
            Skills: SkillSet.None);
        ProcessOutcome outcome = await ProcessRunner.RunToFirstLineAsync(ClaudeCommand.Build(request, environment));
        string exactModel = Transcript.Read(outcome.Output).InitModel;
        return exactModel.Length > 0
            ? exactModel
            : throw new InvalidOperationException(
                $"Claude Code did not say which model {model.Name} is: {outcome.Errors.Trim()}");
    }
}
