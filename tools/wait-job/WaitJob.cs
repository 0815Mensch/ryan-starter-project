#:property PublishAot=false
#:property RestoreLockedMode=true
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Tools;

internal static class WaitJob
{
    private const double DefaultMinutes = 25;
    private const int TimedOutExitCode = 124;
    private const int CannotRunExitCode = 2;
    private const int ReadBufferChars = 4096;
    private const string TimeoutOption = "--timeout";
    private const string LogFolderPrefix = "wait-job-";
    private const string LogFileName = "job.log";

    private static readonly TimeSpan LeftBehindOutputGrace = TimeSpan.FromMilliseconds(500);

    public static int Main(string[] arguments) => arguments switch
    {
        [TimeoutOption, string minutes, .. string[] job] => RunWithLimit(minutes, job),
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
        if (job is [] or ["", ..])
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
        string path = Path.Combine(Directory.CreateTempSubdirectory(LogFolderPrefix).FullName, LogFileName);
        using JobLog log = new JobLog(path);
        Task[] readers =
        [
            CopyAsync(process.StandardOutput, log.Output, log),
            CopyAsync(process.StandardError, log.Error, log),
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
        string ending = $"after {seconds} s, all output in {path}";
        if (hasEnded && process.ExitCode == 0)
        {
            Console.WriteLine($"ok {ending}");
            return 0;
        }

        string result = hasEnded ? $"failed with exit code {process.ExitCode}" : "stopped at the time limit";
        PrintWithLastLines($"{result} {ending}:", log);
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

    private static async Task CopyAsync(StreamReader output, OpenLine stream, JobLog log)
    {
        char[] buffer = new char[ReadBufferChars];
        int count = await output.ReadAsync(buffer);
        while (count > 0)
        {
            log.Add(stream, buffer.AsSpan(0, count));
            count = await output.ReadAsync(buffer);
        }
    }

    private sealed class JobLog(string path) : IDisposable
    {
        private const int KeptLines = 10;

        private readonly StreamWriter _file = new StreamWriter(path);
        private readonly Queue<string> _lastLines = new Queue<string>();
        private readonly Lock _lock = new Lock();
        private bool _isClosed;

        public OpenLine Output { get; } = new OpenLine();

        public OpenLine Error { get; } = new OpenLine();

        public void Add(OpenLine stream, ReadOnlySpan<char> text)
        {
            lock (_lock)
            {
                if (!_isClosed)
                {
                    WriteFinishedLines(stream, text);
                }
            }
        }

        public void Close()
        {
            lock (_lock)
            {
                WriteUnfinishedLines();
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

        private void WriteFinishedLines(OpenLine stream, ReadOnlySpan<char> text)
        {
            foreach (char next in text)
            {
                string? line = stream.AddAndTakeIfFinished(next);
                if (line is not null)
                {
                    Write(line);
                }
            }

            _file.Flush();
        }

        private void WriteUnfinishedLines()
        {
            string[] rests = [Output.TakeRest(), Error.TakeRest()];
            foreach (string rest in rests.Where(rest => rest.Length > 0))
            {
                Write(rest);
            }

            _file.Flush();
        }

        private void Write(string line)
        {
            _file.WriteLine(line);
            _lastLines.Enqueue(line);
            if (_lastLines.Count > KeptLines)
            {
                _lastLines.Dequeue();
            }
        }
    }

    private sealed class OpenLine
    {
        private readonly StringBuilder _text = new StringBuilder();
        private bool _isAfterCarriageReturn;

        public string? AddAndTakeIfFinished(char next)
        {
            bool completesWindowsBreak = _isAfterCarriageReturn && next == '\n';
            _isAfterCarriageReturn = next == '\r';
            if (completesWindowsBreak)
            {
                return null;
            }

            if (next is '\r' or '\n')
            {
                return TakeRest();
            }

            _text.Append(next);
            return null;
        }

        public string TakeRest()
        {
            string rest = _text.ToString();
            _text.Clear();
            return rest;
        }
    }
}
