using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class PlannedRuns(RepeatedRuns runs, TicketRun run, RepositoryFiles files)
{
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
        foreach (ScheduledRun next in planned)
        {
            TicketRunOutcome outcome = await runs.RunPastStopsAsync(next.Ticket, next.Setup, next.Repeat);
            if (outcome is not Stored)
            {
                string reason = outcome.Summary.ReplaceLineEndings(" ");
                failed.Add($"- {next.Setup.FolderName} on {next.Ticket.Name}, repeat {next.Repeat}: {reason}");
            }
        }

        return DescribeEnd(failed);
    }

    private static string DescribeEnd(List<string> failed)
    {
        if (failed.Count == 0)
        {
            return "";
        }

        string[] lines = ["", "## Runs that stored nothing", "", .. failed];
        return string.Join("\n", lines) + "\n";
    }
}

public sealed record ScheduledRun(Setup Setup, Ticket Ticket, int Repeat)
{
    public StageRun ToStageRun() => new StageRun(Setup: Setup.FolderName, Ticket: Ticket.Name);
}
