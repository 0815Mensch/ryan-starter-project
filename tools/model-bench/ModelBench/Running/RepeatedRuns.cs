using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class RepeatedRuns(TicketRun run, RunOptions options, TimeProvider time, TextWriter output)
{
    private static readonly TimeSpan ResetMargin = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan UnknownResetWait = TimeSpan.FromMinutes(15);

    public async Task<IReadOnlyList<RunResult>> RunAsync(Ticket ticket, Setup setup, int repeats)
    {
        List<RunResult> results = [];
        foreach (int repeat in Enumerable.Range(1, repeats))
        {
            await output.WriteLineAsync($"{setup.FolderName} on {ticket.Name}, repeat {repeat}");
            TicketRunOutcome outcome = await FinishAsync(ticket, setup, repeat);
            await output.WriteLineAsync($"  {outcome.Summary}");
            if (outcome is not Stored stored)
            {
                break;
            }

            results.Add(stored.Result);
        }

        return results;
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
            await WaitAsync(waiting.ResetsAt);
            outcome = await RunEmptiedAsync(folder, ticket, setup, repeat);
        }

        return outcome;
    }

    private Task<TicketRunOutcome> RunEmptiedAsync(string folder, Ticket ticket, Setup setup, int repeat)
    {
        ResultStore.EmptyRun(folder);
        return run.RunAsync(ticket, setup, repeat);
    }

    private async Task WaitAsync(DateTimeOffset resetsAt)
    {
        DateTimeOffset now = time.GetUtcNow();
        TimeSpan untilReset = resetsAt == UsageLimited.UnknownReset
            ? UnknownResetWait
            : resetsAt + ResetMargin - now;
        TimeSpan wait = TimeSpan.FromTicks(Math.Max(untilReset.Ticks, ResetMargin.Ticks));
        DateTimeOffset resumesAt = TimeZoneInfo.ConvertTime(now + wait, time.LocalTimeZone);
        await output.WriteLineAsync($"  Waiting, resumes at {resumesAt:g}.");
        await Task.Delay(wait, time);
    }
}
