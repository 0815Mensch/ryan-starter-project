using ModelBench.Sandbox;

namespace ModelBench.Running;

public sealed class CurrentRuns(TimeProvider time, TextWriter output, SandboxProgram sandbox)
{
    public async Task<TicketRunOutcome> RunUnlessCurrentAsync(RunSlot slot)
    {
        ScheduledRun run = slot.Run;
        await output.WriteLineAsync($"{run.Setup.FolderName} on {run.Ticket.Name}, repeat {run.Repeat}");
        TicketRunOutcome outcome = await FinishAsync(slot);
        await output.WriteLineAsync($"  {outcome.Summary}");
        return outcome;
    }

    private async Task<TicketRunOutcome> FinishAsync(RunSlot slot)
    {
        if (slot.Earlier is StoredRun earlier && earlier.Key == await slot.CreateKeyAsync())
        {
            await output.WriteLineAsync("  Not run again, nothing it depends on has changed.");
            return earlier.Outcome;
        }

        TicketRunOutcome outcome = await RunEmptiedAsync(slot);
        while (outcome is Waiting waiting)
        {
            await output.WriteLineAsync($"  {waiting.Summary}");
            await new UsageWait(time, output).ForAsync(waiting.ResetsAt);
            outcome = await RunEmptiedAsync(slot);
        }

        return outcome;
    }

    private async Task<TicketRunOutcome> RunEmptiedAsync(RunSlot slot)
    {
        await ResultStore.EmptyRunAsync(slot.Folder, sandbox);
        return await slot.RunAsync();
    }
}

public sealed record RunSlot(
    ScheduledRun Run,
    string Folder,
    StoredRun? Earlier,
    Func<Task<RunKey>> CreateKeyAsync,
    Func<Task<TicketRunOutcome>> RunAsync);

public sealed record StoredRun(RunKey Key, TicketRunOutcome Outcome);
