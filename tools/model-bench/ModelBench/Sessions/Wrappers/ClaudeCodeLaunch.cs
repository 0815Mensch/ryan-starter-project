using System.Globalization;
using ModelBench.Grading;
using ModelBench.Local;
using ModelBench.Sandbox;

namespace ModelBench.Sessions.Wrappers;

public sealed class ClaudeCodeLaunch : IWrapperLaunch
{
    private const string On = "1";

    private const string HostFromSandbox = "host.docker.internal";

    public string Program => "claude";

    public ProcessRequest Prepare(SessionRequest request, string homeFolder)
    {
        Directory.CreateDirectory(homeFolder);
        return new ProcessRequest(
            FileName: Program,
            Arguments: ClaudeCommand.ListArguments(request with { SettingsFile = "" }, "bypassPermissions"),
            Environment: CreateEnvironment(request, homeFolder),
            Folder: request.Folder,
            Input: request.Prompt,
            TimeLimit: request.TimeLeft);
    }

    public RequestCap LimitRequests(SessionRequest request) =>
        RequestCap.ForClaudeCode(request.Skills, request.TurnsLeft);

    public WrapperResult Read(ProcessOutcome process)
    {
        Transcript transcript = Transcript.Read(process.Output);
        SessionOutcome outcome = SessionOutcome.Of(new SessionRun(process, transcript));
        return new WrapperResult(
            outcome is UsageLimited
                ? new Broken("Claude Code reported a usage limit, which a local model does not have.")
                : outcome,
            transcript.SessionId);
    }

    private static Dictionary<string, string> CreateEnvironment(SessionRequest request, string homeFolder)
    {
        string model = request.Model.Name;
        UriBuilder proxy = new UriBuilder(Uri.UriSchemeHttp, HostFromSandbox, SandboxNetwork.ModelProxyPort);
        Dictionary<string, string> environment = new Dictionary<string, string>(DotNetSwitches.All)
        {
            ["ANTHROPIC_BASE_URL"] = proxy.Uri.GetLeftPart(UriPartial.Authority),
            ["ANTHROPIC_AUTH_TOKEN"] = "ollama",
            ["ANTHROPIC_DEFAULT_HAIKU_MODEL"] = model,
            ["ANTHROPIC_DEFAULT_SONNET_MODEL"] = model,
            ["ANTHROPIC_DEFAULT_OPUS_MODEL"] = model,
            ["CLAUDE_CODE_SUBAGENT_MODEL"] = model,
            ["CLAUDE_CODE_MAX_CONTEXT_TOKENS"] = request.ContextSize.ToString(CultureInfo.InvariantCulture),
            ["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"] = On,
            ["CLAUDE_CONFIG_DIR"] = DockerSandbox.LocateInside(homeFolder),
        };
        ClaudeCommand.TurnOffExtras(environment);
        foreach (string name in ClaudeCommand.TemporaryFolderVariables)
        {
            environment[name] = DockerSandbox.LocateInside(request.TempFolder);
        }

        foreach (KeyValuePair<string, string> variable in request.ExtraEnvironment)
        {
            environment[variable.Key] = DockerSandbox.LocateInside(variable.Value);
        }

        return environment;
    }
}
