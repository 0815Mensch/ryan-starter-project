using ModelBench.Sessions;

namespace ModelBench.Local;

public abstract record RequestCap
{
    private const int RequestsPerTurnWithSkills = 3;

    public static RequestCap ForClaudeCode(SkillSet skills, int turns) =>
        skills == SkillSet.None ? new NoCap() : new AtMost(turns);

    public static int CountTurns(ModelChoice model, SkillSet skills, int turns) =>
        model.IsLocal && skills == SkillSet.Full ? RequestsPerTurnWithSkills * turns : turns;
}

public sealed record NoCap : RequestCap;

public sealed record AtMost(int Requests) : RequestCap
{
    public int ErrorsInARow { get; init; } = int.MaxValue;
}
