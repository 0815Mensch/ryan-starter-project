using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class Ladder(RepeatedRuns runs, IReadOnlyList<Ticket> tickets, TextWriter output)
{
    public const int TopTier = 5;

    private const int TicketsPerTier = 3;

    public const int RunsPerTicket = 3;

    public const int RunsPerTier = TicketsPerTier * RunsPerTicket;

    private const int PassesNeeded = 8;

    public static bool IsTierPassed(IReadOnlyList<RunResult> tierRuns) =>
        tierRuns.Count(run => run.IsPassed) >= PassesNeeded;

    public static bool FailsNearlyEverything(IReadOnlyList<RunResult> tierOneRuns) =>
        Fallback.IsDue([.. tierOneRuns.Where(run => run.Repeat <= RunsPerTicket)], RunsPerTier);

    public async Task<LadderResult> RunAsync(Setup setup)
    {
        int passedInAll = 0;
        foreach (int tier in Enumerable.Range(1, TopTier))
        {
            Ticket[] ready =
                [.. tickets.Where(ticket => ticket.Tier == tier && File.Exists(ticket.ReferenceDiff))];
            if (ready.Length != TicketsPerTier)
            {
                return new Halted(tier, $"it needs {TicketsPerTier} tickets with a reference.diff, not {ready.Length}");
            }

            IReadOnlyList<RunResult> results = await RunTierAsync(setup, ready);
            if (results.Count < RunsPerTier)
            {
                return new Interrupted(tier);
            }

            int passed = results.Count(result => result.IsPassed);
            passedInAll += passed;
            await output.WriteLineAsync($"{setup.FolderName}, tier {tier}: {passed} of {RunsPerTier} runs passed.");
            if (!IsTierPassed(results))
            {
                return new Climbed(tier - 1, Passed: passedInAll, Runs: tier * RunsPerTier);
            }
        }

        return new Climbed(TopTier, Passed: passedInAll, Runs: TopTier * RunsPerTier);
    }

    private async Task<IReadOnlyList<RunResult>> RunTierAsync(Setup setup, IReadOnlyList<Ticket> ready)
    {
        List<RunResult> results = [];
        foreach (Ticket ticket in ready)
        {
            IReadOnlyList<RunResult> made = await runs.RunAsync(ticket, setup, RunsPerTicket);
            results.AddRange(made);
            if (made.Count < RunsPerTicket)
            {
                break;
            }
        }

        return results;
    }
}

public abstract record LadderResult(string Summary);

public sealed record Climbed(int HighestPassedTier, int Passed, int Runs)
    : LadderResult($"Highest tier passed: {HighestPassedTier}.");

public sealed record Halted(int Tier, string Why) : LadderResult($"Halted at tier {Tier}: {Why}.");

public sealed record Interrupted(int Tier) : LadderResult($"Interrupted at tier {Tier}.");
