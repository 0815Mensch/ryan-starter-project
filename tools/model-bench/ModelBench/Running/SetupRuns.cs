using ModelBench.Copies;
using ModelBench.Judging;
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

    public async Task<bool> ClimbAsync(IReadOnlyList<Setup> setups, IReadOnlyList<Ticket> tickets, int repeats)
    {
        Ladder ladder = new Ladder(runs, tickets, output);
        bool isEveryClimbDone = true;
        foreach (Setup setup in setups)
        {
            LadderResult result = await ClimbWithFallbackAsync(ladder, setup, repeats);
            if (result is Interrupted)
            {
                return false;
            }

            isEveryClimbDone &= result is Climbed or Undecided;
        }

        return isEveryClimbDone;
    }

    private async Task<LadderResult> ClimbWithFallbackAsync(Ladder ladder, Setup setup, int repeats)
    {
        LadderResult result = await ClimbOneAsync(ladder, setup, repeats);
        if (result is not Climbed climbed || !setup.UsesSkills || !Fallback.IsDue(climbed.Passed, climbed.Runs))
        {
            return result;
        }

        Setup unskilled = setup.WithoutSkills();
        string refusal = unskilled.RefuseUnbuilt();
        await output.WriteLineAsync(FallbackNotes.Say(setup, refusal));
        return refusal.Length == 0 ? await ClimbOneAsync(ladder, unskilled, repeats) : result;
    }

    private async Task<LadderResult> ClimbOneAsync(Ladder ladder, Setup setup, int repeats)
    {
        LadderResult result = await ladder.RunAsync(setup, repeats);
        await output.WriteLineAsync($"{setup.FolderName}: {result.Summary}");
        return result;
    }
}
