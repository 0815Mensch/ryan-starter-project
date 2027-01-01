using ModelBench.Local;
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

    public IReadOnlyList<string> ReviewKinds { get; init; } = [];

    public bool HasFinishedSpecReview { get; init; }

    public int ReviewRounds { get; init; }

    public ReviewVerdict ReviewVerdict { get; init; }

    public TimeSpan WallTime { get; init; }

    public IReadOnlyList<SessionTime> SessionTimes { get; init; } = [];

    public IReadOnlyList<WrapperVersion> Versions { get; init; } = [];

    public IReadOnlyList<string> OllamaVersions { get; init; } = [];

    public FirstRequest? FirstRequest { get; init; }

    public IReadOnlyList<LocalLoad> LocalLoads { get; init; } = [];

    public RunOrigin? Origin { get; init; }

    public IReadOnlyList<RoleSurface> LaunchSurfaces { get; init; } = [];

    public int Turns { get; init; }

    public int ServerRequests { get; init; }
}

public sealed record SpecStored(SpecResult Result) : TicketRunOutcome(
    Result.Reason == FailReason.None ? "Stored with a spec." : $"Stored as failed: {Result.Reason}.");
