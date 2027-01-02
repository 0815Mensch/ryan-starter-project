using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace ModelBench.Sessions;

public static class ProcessRunner
{
    private static readonly TimeSpan TimeForLastOutput = TimeSpan.FromSeconds(5);

    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public static async Task<ProcessOutcome> RunAsync(ProcessRequest request)
    {
        using Process process = new Process { StartInfo = CreateStartInfo(request) };
        using IProgramTree programs = ProgramTree.Create();
        DiskWatch disk = DiskWatch.Start(request.Disk);
        try
        {
            programs.Start(process);
        }
        catch (Win32Exception exception)
        {
            return new NotStarted(exception.Message);
        }

        ProgramStreams streams = ProgramStreams.Open(process, request);
        bool hasEnded = await HasReachedEndAsync(process, streams, disk, request.TimeLimit);
        process.Kill(entireProcessTree: true);
        await programs.StopAllAsync();
        await EndsWithinAsync(Task.WhenAll(streams.Closed, process.WaitForExitAsync()), TimeForLastOutput);
        return Describe(process, streams, disk, hasEnded);
    }

    public static Task<ProcessOutcome> RunToFirstLineAsync(ProcessRequest request) =>
        RunAsync(request with { IsLastLine = static _ => true });

    private static async Task<bool> HasReachedEndAsync(
        Process process,
        ProgramStreams streams,
        DiskWatch disk,
        TimeSpan limit)
    {
        using CancellationTokenSource stopWatching = new CancellationTokenSource();
        Task filled = disk.WaitUntilFilledAsync(stopWatching.Token);
        Task end = Task.WhenAny(process.WaitForExitAsync(), streams.LastLine, streams.Overflow, filled);
        bool hasEnded = await EndsWithinAsync(end, limit);
        await stopWatching.CancelAsync();
        return hasEnded;
    }

    private static ProcessOutcome Describe(Process process, ProgramStreams streams, DiskWatch disk, bool hasEnded)
    {
        if (disk.HasFilled())
        {
            return new FilledDisk(streams.Output, streams.Errors);
        }

        if (streams.Overflow.IsCompleted)
        {
            return new OverOutputLimit(streams.Output, streams.Errors);
        }

        return (hasEnded, streams.LastLine.IsCompleted) switch
        {
            (false, _) => new TimedOut(streams.Output, streams.Errors),
            (true, true) => new CutShort(streams.Output, streams.Errors),
            (true, false) => new Finished(process.ExitCode, streams.Output, streams.Errors),
        };
    }

    private static ProcessStartInfo CreateStartInfo(ProcessRequest request)
    {
        ProcessStartInfo start = new ProcessStartInfo(request.FileName, request.Arguments)
        {
            WorkingDirectory = request.Folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        start.Environment.Clear();
        foreach (KeyValuePair<string, string> variable in request.Environment)
        {
            start.Environment[variable.Key] = variable.Value;
        }

        return start;
    }

    private static async Task<bool> EndsWithinAsync(Task task, TimeSpan limit)
    {
        using CancellationTokenSource stopDelay = new CancellationTokenSource();
        Task first = await Task.WhenAny(task, Task.Delay(limit, stopDelay.Token));
        await stopDelay.CancelAsync();
        await first;
        return first == task;
    }
}

public sealed record ProcessRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, string> Environment,
    string Folder,
    string Input,
    TimeSpan TimeLimit)
{
    private const long UsualOutputLimit = 64 * 1024 * 1024;

    public Func<string, bool> IsLastLine { get; init; } = static _ => false;

    public long OutputLimit { get; init; } = UsualOutputLimit;

    public DiskSpace Disk { get; init; } = DiskSpace.OfTemporaryFolder;
}

public abstract record ProcessOutcome(string Output, string Errors);

public sealed record Finished(int ExitCode, string Output, string Errors) : ProcessOutcome(Output, Errors);

public sealed record TimedOut(string Output, string Errors) : ProcessOutcome(Output, Errors);

public sealed record CutShort(string Output, string Errors) : ProcessOutcome(Output, Errors);

public sealed record OverOutputLimit(string Output, string Errors) : ProcessOutcome(Output, Errors);

public sealed record FilledDisk(string Output, string Errors) : ProcessOutcome(Output, Errors);

public sealed record NotStarted(string Reason) : ProcessOutcome(Output: "", Errors: Reason);
