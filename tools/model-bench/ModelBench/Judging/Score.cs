using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed record Score(
    string Ticket,
    string TicketHash,
    string SpecHash,
    string DiffHash,
    string ReferenceHash,
    string RubricHash,
    string JudgeModel,
    string JudgeSession,
    int Points)
{
    public LaunchSurface? LaunchSurface { get; init; }
}
