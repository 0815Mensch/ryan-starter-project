using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static class FinalsFallback
{
    public static IReadOnlyList<FinalsPair> ListDue(FinalsStanding standing) =>
    [
        .. from wrapper in standing.Finalists
           from model in standing.Models.Except(standing.Skipped)
           let pair = new FinalsPair(wrapper, model)
           where FinalsStanding.Methods.Any(method => IsDue(standing, pair, method))
           select pair,
    ];

    public static IEnumerable<Setup> ListDueSetups(FinalsStanding standing)
    {
        IEnumerable<Setup> screen = standing.ScreenFellBack.Select(pair =>
            StageCall.CreateSetup(pair.Model, pair.Wrapper, ReviewMethod.Handoff));
        IEnumerable<Setup> finals =
            from pair in standing.FellBack
            from method in FinalsStanding.Methods
            where IsDue(standing, pair, method)
            select StageCall.CreateSetup(pair.Model, pair.Wrapper, method);
        return screen.Concat(finals);
    }

    public static IEnumerable<ScheduledRun> ListRuns(FinalsStanding standing, IReadOnlyList<Ticket> tickets) =>
        from pair in standing.FellBack
        from repeat in standing.ListRepeats(pair.Wrapper, pair.Model, ReviewMethod.WithoutSkills)
        from ticket in tickets
        select new ScheduledRun(
            StageCall.CreateSetup(pair.Model, pair.Wrapper, ReviewMethod.WithoutSkills),
            ticket,
            repeat);

    private static bool IsDue(FinalsStanding standing, FinalsPair pair, ReviewMethod method) => Fallback.IsDue(
        standing.Select(pair.Wrapper, pair.Model, method),
        standing.CountWanted(pair.Wrapper, pair.Model, method));
}
