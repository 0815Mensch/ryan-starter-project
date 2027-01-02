using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed record Score(
    string Ticket,
    string TicketHash,
    string SpecHash,
    string DiffHash,
    string ReferenceHash,
    string RubricHash,
    string FrameHash,
    string JudgeModel,
    string JudgeEffort,
    string JudgeSession,
    int Points)
{
    public string Reason { get; init; } = "";

    public LaunchSurface? LaunchSurface { get; init; }
}
