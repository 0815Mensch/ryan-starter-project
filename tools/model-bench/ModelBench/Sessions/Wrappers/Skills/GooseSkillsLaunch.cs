using ModelBench.Local;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Sessions.Wrappers.Skills;

// Goose needs no setting for this: it reads the copy's AGENTS.md and .claude/skills by itself, and the arguments
// without skills give it no subagent tool.
public sealed class GooseSkillsLaunch : IWrapperLaunch
{
    private readonly GooseLaunch _withoutSkills = new GooseLaunch();

    public string Program => _withoutSkills.Program;

    public ProcessRequest Prepare(SessionRequest request, string homeFolder) =>
        SubagentSupport.TurnOnIfContinuous(_withoutSkills.Prepare(request, homeFolder), request, homeFolder);

    public RequestCap LimitRequests(SessionRequest request) => _withoutSkills.LimitRequests(request);

    public WrapperResult Read(ProcessOutcome process) => _withoutSkills.Read(process);
}
