#:property PublishAot=false
#:property RestoreLockedMode=true
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Tools;

internal static class WaitJob
{
    private const double DefaultMinutes = 25;
    private const int TimedOutExitCode = 124;
    private const int CannotRunExitCode = 2;

    private static readonly TimeSpan OutputGrace = TimeSpan.FromMilliseconds(500);

    public static int Main(string[] arguments) => arguments switch
    {
        ["--timeout", var minutes, .. var job] => RunWithLimit(minutes, job),
        _ => Run(arguments, TimeSpan.FromMinutes(DefaultMinutes)),
    };

    private static int RunWithLimit(string minutes, string[] job)
    {
        bool isLimit = double.TryParse(minutes, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            && number > 0
            && number <= TimeSpan.FromMilliseconds(int.MaxValue).TotalMinutes;
        return isLimit
            ? Run(job, TimeSpan.FromMinutes(number))
            : Refuse($"Not a time limit in minutes: {minutes}");
    }

    private static int Refuse(string reason)
    {
        Console.WriteLine(reason);
        return CannotRunExitCode;
    }

    private static int Run(string[] job, TimeSpan limit)
    {
        if (job.Length == 0)
        {
            return Refuse("No program given");
        }

        ProcessStartInfo start = new ProcessStartInfo(job[0], job[1..])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        try
        {
            using Process process = Process.Start(start)
                ?? throw new InvalidOperationException($"{job[0]} did not start.");
            return Watch(process, limit);
        }
        catch (Win32Exception failure)
        {
            return Refuse($"Cannot start {job[0]}: {failure.Message}");
        }
    }

    private static int Watch(Process process, TimeSpan limit)
    {
        Stopwatch watch = Stopwatch.StartNew();
        process.StandardInput.Close();
        string path = Path.Combine(Directory.CreateTempSubdirectory("wait-job-").FullName, "job.log");
        using JobLog log = new JobLog(path);
        Task[] readers = [CopyAsync(process.StandardOutput, log), CopyAsync(process.StandardError, log)];
        bool hasEnded = process.WaitForExit(limit);
        if (!hasEnded)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }

        // A process the job left behind can hold the output open for as long as it lives.
        Task.WaitAll(readers, OutputGrace);
        long seconds = (long)watch.Elapsed.TotalSeconds;
        if (hasEnded && process.ExitCode == 0)
        {
            Console.WriteLine($"ok after {seconds} s, all output in {path}");
            return 0;
        }

        string result = hasEnded ? $"failed with exit code {process.ExitCode}" : "stopped at the time limit";
        Console.WriteLine($"{result} after {seconds} s, all output in {path}:");
        foreach (string line in log.ReadLastLines())
        {
            Console.WriteLine(line);
        }

        return hasEnded ? process.ExitCode : TimedOutExitCode;
    }

    private static async Task CopyAsync(StreamReader output, JobLog log)
    {
        while (await output.ReadLineAsync() is string line)
        {
            log.Add(line);
        }
    }

    private sealed class JobLog(string path) : IDisposable
    {
        private const int KeptLines = 10;

        private readonly StreamWriter _file = new StreamWriter(path) { AutoFlush = true };
        private readonly Queue<string> _lastLines = new Queue<string>();
        private readonly Lock _lock = new Lock();
        private bool _isClosed;

        public void Add(string line)
        {
            lock (_lock)
            {
                if (_isClosed)
                {
                    return;
                }

                _file.WriteLine(line);
                _lastLines.Enqueue(line);
                if (_lastLines.Count > KeptLines)
                {
                    _lastLines.Dequeue();
                }
            }
        }

        public List<string> ReadLastLines()
        {
            lock (_lock)
            {
                return _lastLines.ToList();
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                _isClosed = true;
                _file.Dispose();
            }
        }
    }
}
