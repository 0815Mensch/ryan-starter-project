using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class PlannedRuns(RepeatedRuns runs, TicketRun run, RepositoryFiles files)
{
    private const int StoresNothingInARowToStop = 3;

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

    /// <returns>The section of the report that lists what stored nothing, empty when every run stored.</returns>
    public async Task<string> RunUntilStoresNothingInARowAsync(IReadOnlyList<ScheduledRun> planned)
    {
        List<string> failed = [];
        int storedNothingInARow = 0;
        for (int index = 0; index < planned.Count; index++)
        {
            ScheduledRun next = planned[index];
            TicketRunOutcome outcome = await runs.RunOnceAsync(next.Ticket, next.Setup, next.Repeat);
            if (outcome is Stored)
            {
                storedNothingInARow = 0;
                continue;
            }

            string reason = outcome.Summary.ReplaceLineEndings(" ");
            failed.Add($"- {next.Setup.FolderName} on {next.Ticket.Name}: {reason}");
            storedNothingInARow++;
            if (storedNothingInARow == StoresNothingInARowToStop)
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
