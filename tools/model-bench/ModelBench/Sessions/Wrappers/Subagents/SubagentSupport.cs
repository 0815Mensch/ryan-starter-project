namespace ModelBench.Sessions.Wrappers.Subagents;

public abstract record SubagentSupport
{
    private static readonly Dictionary<Wrapper, ISubagentSettings> Settings =
        new Dictionary<Wrapper, ISubagentSettings>
        {
            [Wrapper.ClaudeCode] = new ClaudeCodeSubagents(),
        };

    private protected SubagentSupport()
    {
    }

    public static SubagentSupport For(Wrapper wrapper) =>
        Settings.TryGetValue(wrapper, out ISubagentSettings? settings) ? new Built(settings) : new NotBuilt();

    public static ProcessRequest TurnOnIfContinuous(
        ProcessRequest command,
        SessionRequest request,
        string homeFolder) =>
        (request.Skills, For(request.Wrapper)) switch
        {
            (not SkillSet.Full, _) => command,
            (_, Built built) => built.Settings.TurnOn(command, homeFolder),
            _ => throw new NotSupportedException($"{request.Wrapper} cannot run as a continuous worker yet."),
        };
}

public sealed record Built(ISubagentSettings Settings) : SubagentSupport;

public sealed record NotBuilt : SubagentSupport;
