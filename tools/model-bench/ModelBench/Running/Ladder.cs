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

    public static bool IsDeciding(int repeat) => repeat <= RunsPerTicket;

    public static bool IsTierPassed(IReadOnlyList<RunResult> tierRuns) =>
        tierRuns.Count(run => run.IsPassed) >= PassesNeeded;

    public static bool FailsNearlyEverything(IReadOnlyList<RunResult> tierOneRuns) =>
        Fallback.IsDue([.. tierOneRuns.Where(run => IsDeciding(run.Repeat))], RunsPerTier);

    public async Task<LadderResult> RunAsync(Setup setup, int repeats)
    {
        int passedInAll = 0;
        foreach (int tier in Enumerable.Range(1, TopTier))
        {
            Ticket[] ready = ListReady(tier);
            if (ready.Length != TicketsPerTier)
            {
                return new Halted(tier, $"it needs {TicketsPerTier} tickets with a reference.diff, not {ready.Length}");
            }

            IReadOnlyList<RunResult> results = await RunTierAsync(setup, ready, repeats);
            if (results.Count < TicketsPerTier * repeats)
            {
                return new Interrupted(tier);
            }

            if (repeats < RunsPerTicket)
            {
                return new Undecided();
            }

            RunResult[] deciding = [.. results.Where(result => IsDeciding(result.Repeat))];
            passedInAll += await SayPassedAsync(setup, tier, deciding);
            if (!IsTierPassed(deciding))
            {
                return new Climbed(tier - 1, Passed: passedInAll, Runs: tier * RunsPerTier);
            }
        }

        return new Climbed(TopTier, Passed: passedInAll, Runs: TopTier * RunsPerTier);
    }

    private Ticket[] ListReady(int tier) =>
        [.. tickets.Where(ticket => ticket.Tier == tier && File.Exists(ticket.ReferenceDiff))];

    private async Task<int> SayPassedAsync(Setup setup, int tier, IReadOnlyList<RunResult> deciding)
    {
        int passed = deciding.Count(result => result.IsPassed);
        await output.WriteLineAsync($"{setup.FolderName}, tier {tier}: {passed} of {RunsPerTier} runs passed.");
        return passed;
    }

    private async Task<IReadOnlyList<RunResult>> RunTierAsync(
        Setup setup,
        IReadOnlyList<Ticket> ready,
        int repeats)
    {
        List<RunResult> results = [];
        foreach (Ticket ticket in ready)
        {
            IReadOnlyList<RunResult> made = await runs.RunAsync(ticket, setup, repeats);
            results.AddRange(made);
            if (made.Count < repeats)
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

public sealed record Undecided() : LadderResult("No tier is decided: that takes a call of 3 or more repeats.");

public sealed record Halted(int Tier, string Why) : LadderResult($"Halted at tier {Tier}: {Why}.");

public sealed record Interrupted(int Tier) : LadderResult($"Interrupted at tier {Tier}.");
