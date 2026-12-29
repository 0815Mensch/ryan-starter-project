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
    private static readonly Dictionary<Wrapper, IWrapperLaunch> Built = new Dictionary<Wrapper, IWrapperLaunch>
    {
        [Wrapper.ClaudeCode] = new ClaudeCodeLaunch(),
        [Wrapper.OpenCode] = new OpenCodeLaunch(),
        [Wrapper.Codex] = new CodexLaunch(),
        [Wrapper.Pi] = new PiLaunch(),
        [Wrapper.Qwen] = new QwenLaunch(),
    };

    public static bool IsBuilt(Wrapper wrapper) => Built.ContainsKey(wrapper);

    public static IWrapperLaunch Find(Wrapper wrapper) => Built[wrapper];
}
