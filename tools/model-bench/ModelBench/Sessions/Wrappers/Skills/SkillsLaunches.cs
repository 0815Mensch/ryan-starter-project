namespace ModelBench.Sessions.Wrappers.Skills;

public sealed record SkillsLaunches(IReadOnlyDictionary<Wrapper, IWrapperLaunch> Launches)
{
    public static SkillsLaunches Usual { get; } = new SkillsLaunches(new Dictionary<Wrapper, IWrapperLaunch>
    {
        [Wrapper.ClaudeCode] = new ClaudeCodeLaunch(),
        [Wrapper.OpenCode] = new OpenCodeSkillsLaunch(),
        [Wrapper.Goose] = new GooseSkillsLaunch(),
        [Wrapper.Codex] = new CodexSkillsLaunch(),
        [Wrapper.Pi] = new PiSkillsLaunch(),
        [Wrapper.Qwen] = new QwenSkillsLaunch(),
    });

    public static SkillsLaunch For(Wrapper wrapper) => Usual.Find(wrapper);

    public SkillsLaunch Find(Wrapper wrapper) =>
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
