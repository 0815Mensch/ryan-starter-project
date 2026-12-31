using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench;

public sealed class SpecTestCommand(SpecRun run, RunOptions options, CurrentRuns runs)
{
    public async Task<ExitCode> RunAsync(IReadOnlyList<Setup> setups, IReadOnlyList<Ticket> tickets, int repeats)
    {
        IEnumerable<ScheduledRun> planned =
            from setup in setups
            from ticket in tickets
            from repeat in Enumerable.Range(1, repeats)
            select new ScheduledRun(setup, ticket, repeat);
        foreach (ScheduledRun next in planned)
        {
            if (await runs.RunUnlessCurrentAsync(PlanSlot(next)) is not SpecStored)
            {
                return ExitCode.Stopped;
            }
        }

        return ExitCode.Done;
    }

    private RunSlot PlanSlot(ScheduledRun next)
    {
        BuildPlace place = options.BuildHost.Place;
        string folder = options.Store.SpecRunFolder(next.Ticket.Name, next.Setup, next.Repeat, place);
        return new RunSlot(
            next,
            folder,
            Earlier: ResultStore.TryReadSpec(folder, out SpecResult? stored)
                ? new StoredRun(stored.Key, new SpecStored(stored))
                : null,
            CreateKeyAsync: () => run.CreateKeyAsync(next.Ticket, next.Setup),
            RunAsync: () => run.RunAsync(next.Ticket, next.Setup, next.Repeat));
    }
}
