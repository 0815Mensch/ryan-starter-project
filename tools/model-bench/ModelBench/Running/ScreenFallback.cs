using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static class ScreenFallback
{
    public static IEnumerable<ScheduledRun> List(
        StageCall call,
        IReadOnlyList<RunResult> current,
        IReadOnlyList<Ticket> tickets) =>
        ListRuns(ListDue(call, current, tickets), tickets);

    public static IEnumerable<FinalsPair> ListDue(
        StageCall call,
        IReadOnlyList<RunResult> current,
        IReadOnlyList<Ticket> tickets) =>
        from model in call.Models
        from wrapper in call.Wrappers
        where IsDue(StageCall.CreateSetup(model, wrapper, ReviewMethod.Handoff), current, tickets)
        select new FinalsPair(wrapper, model);

    public static IEnumerable<ScheduledRun> ListRuns(
        IEnumerable<FinalsPair> due,
        IReadOnlyList<Ticket> tickets) =>
        from pair in due
        where pair.CanRunWithoutSkills
        from ticket in tickets
        select new ScheduledRun(
            StageCall.CreateSetup(pair.Model, pair.Wrapper, ReviewMethod.WithoutSkills),
            ticket,
            Repeat: 1);

    private static bool IsDue(Setup skilled, IReadOnlyList<RunResult> current, IReadOnlyList<Ticket> tickets)
    {
        HashSet<string> names = [.. tickets.Select(ticket => ticket.Name)];
        RunResult[] stored =
        [
            .. current.Where(run =>
                run.Setup == skilled.FolderName && run.Repeat == 1 && names.Contains(run.Ticket)),
        ];
        return Fallback.IsDue(stored, tickets.Count);
    }
}
