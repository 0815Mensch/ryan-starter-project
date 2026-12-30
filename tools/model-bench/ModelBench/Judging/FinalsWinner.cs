using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

/// <summary>The winner of one half, over the finalists' runs of it. Continuous runs count for none.</summary>
internal static class FinalsWinner
{
    public static Winner Choose(FinalsStanding standing, ReviewMethod half)
    {
        IReadOnlyList<WrapperRuns> ordered = StageReport.Order(standing.Finalists.Select(wrapper =>
            new WrapperRuns(wrapper, [.. standing.Models.SelectMany(model => standing.Select(wrapper, model, half))])));
        bool hasEveryRun = standing.Finalists.All(wrapper => standing.Models.All(model =>
            standing.Select(wrapper, model, half).Count == standing.CountWanted(wrapper, model, half)));
        return (hasEveryRun, ordered.Any(runs => runs.Counted > 0)) switch
        {
            (false, _) => new NoWinner("a finalist lacks a current run of a model and ticket."),
            (_, false) => new NoWinner("no run counted."),
            _ => new Chosen(ordered[0].Wrapper),
        };
    }
}
