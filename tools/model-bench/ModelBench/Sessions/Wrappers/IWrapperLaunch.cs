using ModelBench.Local;

namespace ModelBench.Sessions.Wrappers;

public interface IWrapperLaunch
{
    string Program { get; }

    ProcessRequest Prepare(SessionRequest request, string homeFolder);

    RequestCap LimitRequests(SessionRequest request);

    WrapperResult Read(ProcessOutcome process);
}

public sealed record WrapperResult(SessionOutcome Outcome, string SessionId);

public static class WrapperLaunches
{
    private static readonly Dictionary<Wrapper, IWrapperLaunch> Launches = new Dictionary<Wrapper, IWrapperLaunch>
    {
        [Wrapper.ClaudeCode] = new ClaudeCodeLaunch(),
        [Wrapper.OpenCode] = new OpenCodeLaunch(),
        [Wrapper.Codex] = new CodexLaunch(),
        [Wrapper.Pi] = new PiLaunch(),
        [Wrapper.Qwen] = new QwenLaunch(),
        [Wrapper.Goose] = new GooseLaunch(),
    };

    public static IWrapperLaunch Find(Wrapper wrapper) => Launches[wrapper];
}
