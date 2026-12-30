using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class UsageWait(TimeProvider time, TextWriter output)
{
    private static readonly TimeSpan ResetMargin = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan UnknownResetWait = TimeSpan.FromMinutes(15);

    public async Task ForAsync(DateTimeOffset resetsAt)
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
