using ModelBench.Sessions;

namespace ModelBench.Local;

public abstract record RequestCap
{
    private const int RequestsPerTurnWithSkills = 3;

    // Without skills Claude Code keeps its own turn cap; with them its subagents would escape it.
    public static RequestCap ForClaudeCode(SkillSet skills, int turns) =>
        skills == SkillSet.None ? new NoCap() : new AtMost(RequestsPerTurnWithSkills * turns);
}

public sealed record NoCap : RequestCap;

public sealed record AtMost(int Requests) : RequestCap;
