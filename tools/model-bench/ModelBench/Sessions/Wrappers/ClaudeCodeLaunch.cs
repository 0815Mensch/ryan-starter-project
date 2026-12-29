using System.Globalization;
using ModelBench.Local;
using ModelBench.Sandbox;

namespace ModelBench.Sessions.Wrappers;

public sealed class ClaudeCodeLaunch : IWrapperLaunch
{
    private const string On = "1";

    public string Program => "claude";

    public ProcessRequest Prepare(SessionRequest request, string homeFolder) =>
        new ProcessRequest(
            FileName: Program,
            Arguments: ClaudeCommand.ListArguments(request with { SettingsFile = "" }, "bypassPermissions"),
            Environment: CreateEnvironment(request, homeFolder),
            Folder: request.Folder,
            Input: request.Prompt,
            TimeLimit: request.TimeLeft);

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
        Dictionary<string, string> environment = SandboxEnvironment.Create(request);
        Dictionary<string, string> ofClaudeCode = new Dictionary<string, string>
        {
            ["ANTHROPIC_BASE_URL"] = SandboxEnvironment.ProxyAddress,
            ["ANTHROPIC_AUTH_TOKEN"] = SandboxEnvironment.ApiKey,
            ["ANTHROPIC_DEFAULT_HAIKU_MODEL"] = model,
            ["ANTHROPIC_DEFAULT_SONNET_MODEL"] = model,
            ["ANTHROPIC_DEFAULT_OPUS_MODEL"] = model,
            ["CLAUDE_CODE_SUBAGENT_MODEL"] = model,
            ["CLAUDE_CODE_MAX_CONTEXT_TOKENS"] = request.ContextSize.ToString(CultureInfo.InvariantCulture),
            ["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"] = On,
            ["CLAUDE_CONFIG_DIR"] = DockerSandbox.LocateInside(homeFolder),
        };
        ClaudeCommand.TurnOffExtras(ofClaudeCode, request.Skills);
        foreach (KeyValuePair<string, string> variable in ofClaudeCode)
        {
            environment[variable.Key] = variable.Value;
        }

        return environment;
    }
}
