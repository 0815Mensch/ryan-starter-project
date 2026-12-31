using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Judging;

internal static class FinalsWinner
{
    public static Winner Choose(FinalsStanding standing)
    {
        IReadOnlyList<WrapperRuns> ordered = StageReport.Order(standing.Finalists.Select(wrapper =>
            new WrapperRuns(
                wrapper,
                [.. standing.Models.SelectMany(model => SelectHandoff(standing, wrapper, model))])));
        bool hasEveryRun = standing.Finalists.All(wrapper => standing.Models.All(model =>
            SelectHandoff(standing, wrapper, model).Count
            == standing.CountWanted(wrapper, model, ReviewMethod.Handoff)));
        return (hasEveryRun, ordered.Any(runs => runs.Counted > 0)) switch
        {
            (false, _) => new NoWinner("a finalist lacks a current run of a model and ticket."),
            (_, false) => new NoWinner("no run counted."),
            _ => new Chosen(ordered[0].Wrapper),
        };
    }

    private static IReadOnlyList<RunResult> SelectHandoff(
        FinalsStanding standing,
        Wrapper wrapper,
        ModelChoice model) => standing.Select(wrapper, model, ReviewMethod.Handoff);
}
