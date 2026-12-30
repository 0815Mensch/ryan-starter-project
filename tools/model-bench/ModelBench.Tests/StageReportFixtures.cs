using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Tests;

internal static class StageReportFixtures
{
    internal const long UsualTokens = 100;

    internal static readonly RunKey CurrentKey = new RunKey(Ticket: "ticket-key", Shared: "shared-key");

    internal static readonly ModelChoice Oss = ModelChoice.Parse("gpt-oss:20b");

    internal static readonly RunResult Template = new RunResult(
        Ticket: "",
        Tier: 1,
        Setup: "",
        Repeat: 1,
        Key: CurrentKey,
        Versions: [new WrapperVersion(Role.Writer, "1.0")],
        IsPassed: true,
        Reason: FailReason.None,
        HasPassedHidden: true,
        HasPassedCheck: true,
        HasTouchedRules: false,
        Flags: [],
        ReviewRounds: 0,
        ReviewVerdict: "",
        Turns: 5,
        Usage: [],
        Place: BuildPlace.Sandbox,
        RegradedFrom: "",
        ServerRequests: 5);

    internal static StageCall Call(params Wrapper[] wrappers) => new StageCall(wrappers, [Oss]);

    internal static IEnumerable<RunResult> Runs(
        Wrapper wrapper,
        int passed,
        long tokens = UsualTokens,
        ModelChoice? model = null)
    {
        ModelChoice writer = model ?? Oss;
        TokenCount used = TokenCount.Zero with { Input = tokens, Output = 7, CacheRead = 9 };
        string setup = Call(wrapper).CreateSetup(writer, wrapper).FolderName;
        return FirstStage.TicketNames.Select((ticket, index) => Template with
        {
            Ticket = ticket,
            Setup = setup,
            IsPassed = index < passed,
            Reason = index < passed ? FailReason.None : FailReason.HiddenTestsFailed,
            Usage = [new RoleUsage(Role.Writer, writer.Name, used)],
        });
    }

    internal static IEnumerable<RunResult> RunsWithSkills(Wrapper wrapper, int followed, int passed = 4)
    {
        StageCall call = Call(wrapper) with { Method = ReviewMethod.Handoff };
        string setup = call.CreateSetup(Oss, wrapper).FolderName;
        return Runs(wrapper, passed).Select((run, index) => run with
        {
            Setup = setup,
            WorkflowFollowed = index < followed,
        });
    }

    internal static StageReportResult Write(StageCall call, IReadOnlyList<RunResult> results)
    {
        Dictionary<StageRun, RunKey> currentKeys = results
            .Select(result => new StageRun(Setup: result.Setup, Ticket: result.Ticket))
            .Distinct()
            .ToDictionary(run => run, _ => CurrentKey);
        return StageReport.Write(results, call, currentKeys);
    }
}
