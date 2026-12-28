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

public sealed record RunKey(string Ticket, string Shared)
{
    public static readonly RunKey Unknown = new RunKey(Ticket: "", Shared: "");
}

public enum BuildPlace
{
    Local,
    Sandbox,
}
