namespace ModelBench.Running;

public sealed class StageStops(TimeProvider time, TextWriter output)
{
    private const int MoreTries = 3;

    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(5);

    public async Task<TicketRunOutcome> RetryAsync(Func<Task<TicketRunOutcome>> runAsync)
    {
        TicketRunOutcome outcome = await runAsync();
        for (int more = 1; more <= MoreTries && outcome is Stopped or ThrownOut; more++)
        {
            await output.WriteLineAsync($"  Trying again in {Pause.TotalMinutes} minutes, {more} of {MoreTries}.");
            await Task.Delay(Pause, time);
            outcome = await runAsync();
        }

        return outcome;
    }
}
