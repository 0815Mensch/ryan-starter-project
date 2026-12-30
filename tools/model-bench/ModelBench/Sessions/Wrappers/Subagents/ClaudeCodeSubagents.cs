namespace ModelBench.Sessions.Wrappers.Subagents;

public sealed class ClaudeCodeSubagents : ISubagentSettings
{
    // The arguments of ClaudeCommand already hold the subagent tool.
    public ProcessRequest TurnOn(ProcessRequest command, string homeFolder) => command;
}
