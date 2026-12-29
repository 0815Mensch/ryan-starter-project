using System.Collections.Concurrent;
using System.Globalization;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sandbox;

namespace ModelBench.Sessions;

public static class ClaudeCommand
{
    public static readonly IReadOnlyList<string> TemporaryFolderVariables = ["TMPDIR", "TEMP", "TMP"];

    private const string On = "1";

    private const string HostFromSandbox = "host.docker.internal";

    private static readonly string[] ProgramNames =
        OperatingSystem.IsWindows() ? ["claude.exe", "claude.cmd"] : ["claude"];

    private static readonly StringComparer VariableNames =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static ProcessRequest Build(SessionRequest request, IReadOnlyDictionary<string, string> environment)
    {
        IReadOnlyDictionary<string, string> isolated = IsolateEnvironment(request, environment);
        return new ProcessRequest(
            FileName: LocateProgram(isolated),
            Arguments: ListArguments(request),
            Environment: isolated,
            Folder: request.Folder,
            Input: request.Prompt,
            TimeLimit: request.TimeLeft);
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

        foreach (KeyValuePair<string, string> variable in ListServerVariables(request))
        {
            isolated[variable.Key] = variable.Value;
        }

        foreach (string name in TemporaryFolderVariables)
        {
            isolated[name] = request.TempFolder;
        }

        isolated[HasSkills(request) ? "CLAUDE_CODE_DISABLE_BUNDLED_SKILLS" : "CLAUDE_CODE_DISABLE_CLAUDE_MDS"] = On;
        isolated["CLAUDE_CODE_DISABLE_AUTO_MEMORY"] = On;
        isolated["CLAUDE_CODE_DISABLE_BACKGROUND_TASKS"] = On;
        BuildServers.TurnOff(isolated);
        return isolated;
    }

    private static Dictionary<string, string> ListServerVariables(SessionRequest request)
    {
        if (!request.Model.IsLocal)
        {
            return [];
        }

        string model = request.Model.Name;
        UriBuilder proxy = new UriBuilder(Uri.UriSchemeHttp, HostFromSandbox, SandboxNetwork.ModelProxyPort);
        return new Dictionary<string, string>
        {
            ["ANTHROPIC_BASE_URL"] = proxy.Uri.GetLeftPart(UriPartial.Authority),
            ["ANTHROPIC_AUTH_TOKEN"] = "ollama",
            ["ANTHROPIC_DEFAULT_HAIKU_MODEL"] = model,
            ["ANTHROPIC_DEFAULT_SONNET_MODEL"] = model,
            ["ANTHROPIC_DEFAULT_OPUS_MODEL"] = model,
            ["CLAUDE_CODE_SUBAGENT_MODEL"] = model,
            ["CLAUDE_CODE_MAX_CONTEXT_TOKENS"] = request.ContextSize.ToString(CultureInfo.InvariantCulture),
            ["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"] = On,
        };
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

    private static string[] ListArguments(SessionRequest request) =>
    [
        "-p",
        "--output-format", "stream-json",
        "--verbose",
        "--model", request.Model.IsLocal ? request.Model.Name : request.ExactModel,
        .. ListOption("--effort", request.Model.IsThinkingSwitch ? "" : request.Model.Level),
        "--max-turns", request.TurnsLeft.ToString(CultureInfo.InvariantCulture),
        "--permission-mode", "acceptEdits",
        "--setting-sources", HasSkills(request) ? "project" : "",
        "--strict-mcp-config",
        .. HasSkills(request) ? Array.Empty<string>() : ["--disable-slash-commands"],
        "--tools", ListTools(request),
        .. ListOption("--settings", request.SettingsFile),
        .. ListOption("--resume", request.ResumeId),
    ];

    private static string ListTools(SessionRequest request)
    {
        string[] skillTools = HasSkills(request) ? ["Skill", "Agent"] : [];
        return request.Role == Role.Judge
            ? ""
            : string.Join(',', Enum.GetNames<SessionTool>().Concat(skillTools));
    }

    private static bool HasSkills(SessionRequest request) => request.Skills == SkillSet.Full;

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
}

public sealed record SessionRun(ProcessOutcome Process, Transcript Transcript);

public interface ISessionRunner
{
    Task<SessionRun> RunAsync(SessionRequest request);
}

public sealed class ClaudeSessions(IReadOnlyDictionary<string, string> environment) : ISessionRunner
{
    public async Task<SessionRun> RunAsync(SessionRequest request)
    {
        ProcessOutcome outcome = await ProcessRunner.RunAsync(ClaudeCommand.Build(request, environment));
        return new SessionRun(outcome, Transcript.Read(outcome.Output));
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
