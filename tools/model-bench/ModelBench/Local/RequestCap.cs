using ModelBench.Sessions;

namespace ModelBench.Local;

public abstract record RequestCap
{
    public static RequestCap ForClaudeCode(SkillSet skills, int turns) =>
        skills == SkillSet.None ? new NoCap() : new AtMost(turns);
}

public sealed record NoCap : RequestCap;

public sealed record AtMost(int Requests) : RequestCap
{
    public int ErrorsInARow { get; init; } = int.MaxValue;
}
