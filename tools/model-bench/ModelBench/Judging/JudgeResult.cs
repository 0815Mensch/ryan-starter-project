namespace ModelBench.Judging;

public abstract record JudgeResult(int Scored);

public sealed record Judged(int Scored, int UnreadableGroups) : JudgeResult(Scored);

public sealed record JudgeStopped(string Reason, int Scored) : JudgeResult(Scored);
