namespace ModelBench.Sessions.Wrappers.Skills;

public static class SkillsLaunches
{
    private static readonly Dictionary<Wrapper, IWrapperLaunch> Launches = new Dictionary<Wrapper, IWrapperLaunch>
    {
        [Wrapper.ClaudeCode] = new ClaudeCodeLaunch(),
        [Wrapper.OpenCode] = new OpenCodeSkillsLaunch(),
        [Wrapper.Goose] = new GooseSkillsLaunch(),
        [Wrapper.Codex] = new CodexSkillsLaunch(),
        [Wrapper.Pi] = new PiSkillsLaunch(),
    };

    public static SkillsLaunch For(Wrapper wrapper) =>
        Launches.TryGetValue(wrapper, out IWrapperLaunch? launch) ? new Built(launch) : new NotBuilt();
}

public abstract record SkillsLaunch
{
    private protected SkillsLaunch()
    {
    }
}

public sealed record Built(IWrapperLaunch Launch) : SkillsLaunch;

public sealed record NotBuilt : SkillsLaunch;
