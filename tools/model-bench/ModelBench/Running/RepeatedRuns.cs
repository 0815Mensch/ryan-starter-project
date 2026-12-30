using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class RepeatedRuns(TicketRun run, RunOptions options, TimeProvider time, TextWriter output)
{
    public async Task<IReadOnlyList<RunResult>> RunAsync(Ticket ticket, Setup setup, int repeats)
    {
        List<RunResult> results = [];
        foreach (int repeat in Enumerable.Range(1, repeats))
        {
            TicketRunOutcome outcome = await LogRunAsync(ticket, setup, repeat);
            if (outcome is not Stored stored)
            {
                break;
            }

            results.Add(stored.Result);
        }

        return results;
    }

    // A run that throws an invalid operation or an I/O error stores nothing, like a stopped run,
    // so the caller can count it. Other exceptions, such as a user's cancel, still end the call.
    public async Task<TicketRunOutcome> RunOnceAsync(Ticket ticket, Setup setup, int repeat)
    {
        try
        {
            return await LogRunAsync(ticket, setup, repeat);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            Stopped stopped = new Stopped(exception.Message);
            await output.WriteLineAsync($"  {stopped.Summary}");
            return stopped;
        }
    }

    private async Task<TicketRunOutcome> LogRunAsync(Ticket ticket, Setup setup, int repeat)
    {
        await output.WriteLineAsync($"{setup.FolderName} on {ticket.Name}, repeat {repeat}");
        TicketRunOutcome outcome = await FinishAsync(ticket, setup, repeat);
        await output.WriteLineAsync($"  {outcome.Summary}");
        return outcome;
    }

    private async Task<TicketRunOutcome> FinishAsync(Ticket ticket, Setup setup, int repeat)
    {
        string folder = options.Store.RunFolder(ticket.Name, setup, repeat, options.BuildHost.Place);
        if (ResultStore.TryRead(folder, out RunResult? finished)
            && finished.Key == await run.CreateKeyAsync(ticket, setup))
        {
            await output.WriteLineAsync("  Not run again, nothing it depends on has changed.");
            return new Stored(finished);
        }

        TicketRunOutcome outcome = await RunEmptiedAsync(folder, ticket, setup, repeat);
        while (outcome is Waiting waiting)
        {
            await output.WriteLineAsync($"  {waiting.Summary}");
            await new UsageWait(time, output).ForAsync(waiting.ResetsAt);
            outcome = await RunEmptiedAsync(folder, ticket, setup, repeat);
        }

        return outcome;
    }

    private Task<TicketRunOutcome> RunEmptiedAsync(string folder, Ticket ticket, Setup setup, int repeat)
    {
        ResultStore.EmptyRun(folder);
        return run.RunAsync(ticket, setup, repeat);
    }
}
