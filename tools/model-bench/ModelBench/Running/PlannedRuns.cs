using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class PlannedRuns(RepeatedRuns runs, TicketRun run, RepositoryFiles files)
{
    private const int HolesInARowToStop = 3;

    public Ticket[] FindStageTickets()
    {
        IReadOnlyList<Ticket> tickets = Ticket.ReadAll(files.BenchFolder);
        return
        [
            .. FirstStage.TicketNames.Select(name => tickets.FirstOrDefault(ticket => ticket.Name == name)
                ?? throw new InvalidOperationException($"A stage needs the ticket {name}.")),
        ];
    }

    public async Task<Dictionary<StageRun, RunKey>> CreateKeysAsync(IEnumerable<ScheduledRun> planned)
    {
        Dictionary<StageRun, RunKey> keys = [];
        foreach (ScheduledRun next in planned)
        {
            StageRun stageRun = next.ToStageRun();
            if (!keys.ContainsKey(stageRun))
            {
                keys[stageRun] = await run.CreateKeyAsync(next.Ticket, next.Setup);
            }
        }

        return keys;
    }

    public async Task<string> RunAndDescribeStoredNothingAsync(IReadOnlyList<ScheduledRun> planned)
    {
        List<string> failed = [];
        int holesInARow = 0;
        for (int index = 0; index < planned.Count; index++)
        {
            ScheduledRun next = planned[index];
            TicketRunOutcome outcome = await runs.RunPastStopsAsync(next.Ticket, next.Setup, next.Repeat);
            if (outcome is Stored)
            {
                holesInARow = 0;
                continue;
            }

            string reason = outcome.Summary.ReplaceLineEndings(" ");
            failed.Add($"- {next.Setup.FolderName} on {next.Ticket.Name}: {reason}");
            // A stopped run is only skipped. Holes in the guard are not tried again, and in a row they end the call.
            holesInARow += outcome is ThrownOut ? 1 : 0;
            if (holesInARow == HolesInARowToStop)
            {
                return DescribeEnd(failed, notAttempted: planned.Count - index - 1);
            }
        }

        return DescribeEnd(failed, notAttempted: 0);
    }

    private static string DescribeEnd(List<string> failed, int notAttempted)
    {
        if (failed.Count == 0)
        {
            return "";
        }

        List<string> lines = ["", "## Runs that stored nothing", "", .. failed];
        if (notAttempted > 0)
        {
            lines.Add("");
            lines.Add($"Runs not attempted: {notAttempted}.");
        }

        return string.Join("\n", lines) + "\n";
    }
}

public sealed record ScheduledRun(Setup Setup, Ticket Ticket, int Repeat)
{
    public StageRun ToStageRun() => new StageRun(Setup: Setup.FolderName, Ticket: Ticket.Name);
}
