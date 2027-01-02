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

    public Task<TicketRunOutcome> RunPastStopsAsync(Ticket ticket, Setup setup, int repeat) =>
        new StageStops(time, output).RetryAsync(() => RunOnceAsync(ticket, setup, repeat));

    private async Task<TicketRunOutcome> RunOnceAsync(Ticket ticket, Setup setup, int repeat)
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

    private Task<TicketRunOutcome> LogRunAsync(Ticket ticket, Setup setup, int repeat)
    {
        string folder = options.Store.RunFolder(ticket.Name, setup, repeat, options.BuildHost.Place);
        return new CurrentRuns(time, output, options.Sandbox).RunUnlessCurrentAsync(new RunSlot(
            new ScheduledRun(setup, ticket, repeat),
            folder,
            Earlier: ResultStore.TryRead(folder, out RunResult? finished)
                ? new StoredRun(finished.Key, new Stored(finished))
                : null,
            CreateKeyAsync: () => run.CreateKeyAsync(ticket, setup),
            RunAsync: () => run.RunAsync(ticket, setup, repeat)));
    }
}
