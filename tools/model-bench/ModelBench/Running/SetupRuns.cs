using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class SetupRuns(RepeatedRuns runs, TextWriter output)
{
    public async Task<bool> RunNamedAsync(IReadOnlyList<Setup> setups, IReadOnlyList<Ticket> named, int repeats)
    {
        foreach ((Setup setup, Ticket ticket) in setups.SelectMany(setup => named.Select(ticket => (setup, ticket))))
        {
            IReadOnlyList<RunResult> results = await runs.RunAsync(ticket, setup, repeats);
            if (results.Count < repeats)
            {
                return false;
            }
        }

        return true;
    }

    public async Task<bool> ClimbAsync(IReadOnlyList<Setup> setups, IReadOnlyList<Ticket> tickets)
    {
        Ladder ladder = new Ladder(runs, tickets, output);
        bool isEveryClimbDone = true;
        foreach (Setup setup in setups)
        {
            LadderResult result = await ladder.RunAsync(setup);
            await output.WriteLineAsync($"{setup.FolderName}: {result.Summary}");
            if (result is Interrupted)
            {
                return false;
            }

            isEveryClimbDone &= result is Climbed;
        }

        return isEveryClimbDone;
    }
}
