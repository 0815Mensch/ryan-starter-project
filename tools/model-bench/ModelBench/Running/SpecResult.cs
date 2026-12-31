using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed record SpecResult(
    string Ticket,
    int Tier,
    string Setup,
    int Repeat,
    RunKey Key,
    FailReason Reason,
    Reply? Reply,
    IReadOnlyList<RoleUsage> Usage,
    BuildPlace Place)
{
    public IReadOnlyList<string> Flags { get; init; } = [];
}

public sealed record SpecStored(SpecResult Result) : TicketRunOutcome(
    Result.Reason == FailReason.None ? "Stored with a spec." : $"Stored as failed: {Result.Reason}.");
