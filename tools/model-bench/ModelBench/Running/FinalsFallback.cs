using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static class FinalsFallback
{
    public static IReadOnlyList<FinalsPair> ListDue(FinalsStanding standing) =>
    [
        .. from wrapper in standing.Finalists
           from model in standing.Models.Except(standing.Skipped)
           where FinalsStanding.Methods.Any(method => Fallback.IsDue(
               standing.Select(wrapper, model, method),
               standing.CountWanted(wrapper, model, method)))
           select new FinalsPair(wrapper, model),
    ];

    public static IEnumerable<ScheduledRun> ListRuns(FinalsStanding standing, IReadOnlyList<Ticket> tickets) =>
        from pair in standing.FellBack
        from repeat in standing.ListRepeats(pair.Wrapper, pair.Model, ReviewMethod.WithoutSkills)
        from ticket in tickets
        select new ScheduledRun(
            StageCall.CreateSetup(pair.Model, pair.Wrapper, ReviewMethod.WithoutSkills),
            ticket,
            repeat);
}
