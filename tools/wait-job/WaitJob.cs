#:property PublishAot=false
#:property RestoreLockedMode=true
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Tools;

internal static partial class WaitJob
{
    private const double DefaultMinutes = 25;
    private const int TimedOutExitCode = 124;
    private const int CannotRunExitCode = 2;

    private static readonly TimeSpan LeftBehindOutputGrace = TimeSpan.FromMilliseconds(500);

    private enum OutputStream
    {
        Output,
        Error,
    }

    public static int Main(string[] arguments) => arguments switch
    {
        ["--timeout", string minutes, .. string[] job] => RunWithLimit(minutes, job),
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
        Task[] readers =
        [
            CopyAsync(process.StandardOutput, OutputStream.Output, log),
            CopyAsync(process.StandardError, OutputStream.Error, log),
        ];
        bool hasEnded = process.WaitForExit(limit);
        if (!hasEnded)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }

        Task.WaitAll(readers, LeftBehindOutputGrace);
        log.Close();
        long seconds = (long)watch.Elapsed.TotalSeconds;
        if (hasEnded && process.ExitCode == 0)
        {
            Console.WriteLine($"ok after {seconds} s, all output in {path}");
            return 0;
        }

        string result = hasEnded ? $"failed with exit code {process.ExitCode}" : "stopped at the time limit";
        PrintWithLastLines($"{result} after {seconds} s, all output in {path}:", log);
        return hasEnded ? process.ExitCode : TimedOutExitCode;
    }

    private static void PrintWithLastLines(string headline, JobLog log)
    {
        Console.WriteLine(headline);
        foreach (string line in log.ReadLastLines())
        {
            Console.WriteLine(line);
        }
    }

    private static async Task CopyAsync(StreamReader output, OutputStream stream, JobLog log)
    {
        char[] buffer = new char[4096];
        int count = await output.ReadAsync(buffer);
        while (count > 0)
        {
            log.Add(stream, new string(buffer, 0, count));
            count = await output.ReadAsync(buffer);
        }
    }

    // A carriage return at the very end may be the first half of a line break, so it stays open.
    [GeneratedRegex(@"(?<=\n|\r(?=[^\n]))")]
    private static partial Regex AfterLineBreak();

    private sealed class JobLog(string path) : IDisposable
    {
        private const int KeptLines = 10;
        private const int LongestOpenLine = 4000;

        private static readonly char[] LineBreaks = ['\r', '\n'];

        private readonly StreamWriter _file = new StreamWriter(path) { AutoFlush = true };
        private readonly Queue<string> _lastLines = new Queue<string>();
        private readonly Lock _lock = new Lock();
        private readonly string[] _openLines = ["", ""];
        private bool _isMidLine;
        private bool _isClosed;

        public void Add(OutputStream stream, string text)
        {
            lock (_lock)
            {
                if (_isClosed)
                {
                    return;
                }

                string[] pieces = AfterLineBreak().Split(_openLines[(int)stream] + text);
                foreach (string line in pieces[..^1])
                {
                    Write(line);
                }

                string open = pieces[^1];
                bool isFinished = open.EndsWith('\n') || open.Length > LongestOpenLine;
                if (isFinished)
                {
                    Write(open);
                }

                _openLines[(int)stream] = isFinished ? "" : open;
            }
        }

        public void Close()
        {
            lock (_lock)
            {
                if (_isClosed)
                {
                    return;
                }

                foreach (string rest in _openLines.Where(line => line.Length > 0))
                {
                    if (_isMidLine)
                    {
                        _file.WriteLine();
                    }

                    Write(rest);
                }

                _isClosed = true;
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
            Close();
            _file.Dispose();
        }

        private void Write(string line)
        {
            _file.Write(line);
            _isMidLine = line.IndexOfAny(LineBreaks, line.Length - 1) < 0;
            _lastLines.Enqueue(line.TrimEnd(LineBreaks));
            if (_lastLines.Count > KeptLines)
            {
                _lastLines.Dequeue();
            }
        }
    }
}
