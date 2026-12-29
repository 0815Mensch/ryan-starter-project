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
    string RegradedFrom);

public enum BuildPlace
{
    Local,
    Sandbox,
    Bubblewrap,
}
