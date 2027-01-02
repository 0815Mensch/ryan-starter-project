using ModelBench.Local;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed record RunResult(
    string Ticket,
    int Tier,
    string Setup,
    int Repeat,
    RunKey Key,
    IReadOnlyList<WrapperVersion> Versions,
    bool IsPassed,
    FailReason Reason,
    bool HasPassedHidden,
    bool HasPassedCheck,
    bool HasTouchedRules,
    IReadOnlyList<string> Flags,
    int ReviewRounds,
    string ReviewVerdict,
    int Turns,
    IReadOnlyList<RoleUsage> Usage,
    BuildPlace Place,
    string RegradedFrom,
    int ServerRequests = 0,
    Reply? Reply = null)
{
    private static readonly FailReason[] SessionLimits =
    [
        FailReason.TurnCap,
        FailReason.TimeCap,
        FailReason.ContextLimit,
        FailReason.OutputLimit,
        FailReason.DiskFull,
        FailReason.SizeLimit,
    ];

    public TimeSpan WallTime { get; init; }

    public IReadOnlyList<SessionTime> SessionTimes { get; init; } = [];

    public IReadOnlyList<string> OllamaVersions { get; init; } = [];

    public FirstRequest? FirstRequest { get; init; }

    public IReadOnlyList<LocalLoad> LocalLoads { get; init; } = [];

    public RunOrigin? Origin { get; init; }

    public IReadOnlyList<string> ReviewKinds { get; init; } = [];

    public IReadOnlyList<string> ReviewVerdicts { get; init; } = [];

    public bool WorkflowFollowed { get; init; }

    public IReadOnlyList<RoleSurface> LaunchSurfaces { get; init; } = [];

    public static bool IsSessionLimit(FailReason reason) => SessionLimits.Contains(reason);
}

public enum BuildPlace
{
    Local,
    Sandbox,
    Bubblewrap,
}

public static class BuildPlaces
{
    private static readonly Dictionary<string, BuildPlace> ByName =
        new Dictionary<string, BuildPlace>(StringComparer.Ordinal)
        {
            ["local"] = BuildPlace.Local,
            ["sandbox"] = BuildPlace.Sandbox,
            ["bwrap"] = BuildPlace.Bubblewrap,
        };

    public static BuildPlace Parse(string text) =>
        ByName.TryGetValue(text, out BuildPlace place)
            ? place
            : throw new FormatException($"--builds needs one of: {string.Join(", ", ByName.Keys)}");
}
