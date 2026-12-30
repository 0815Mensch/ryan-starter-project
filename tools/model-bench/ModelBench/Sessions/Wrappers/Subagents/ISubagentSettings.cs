namespace ModelBench.Sessions.Wrappers.Subagents;

public interface ISubagentSettings
{
    ProcessRequest TurnOn(ProcessRequest command, string homeFolder);
}
