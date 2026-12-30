using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace ModelBench.Sessions;

public static class ProcessRunner
{
    private static readonly TimeSpan TimeForLastOutput = TimeSpan.FromSeconds(5);

    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public static Task<ProcessOutcome> RunAsync(ProcessRequest request) => RunAsync(request, _ => false);

    public static async Task<ProcessOutcome> RunAsync(ProcessRequest request, Func<string, bool> isLastLine)
    {
        using Process process = new Process { StartInfo = CreateStartInfo(request) };
        using IProgramTree programs = ProgramTree.Create();
        try
        {
            programs.Start(process);
        }
        catch (Win32Exception exception)
        {
            return new NotStarted(exception.Message);
        }

        StreamCollector output = new StreamCollector(isLastLine);
        StreamCollector errors = new StreamCollector(_ => false);
        Task streams = Task.WhenAll(
            WriteInputAsync(process.StandardInput, request.Input),
            output.CollectAsync(process.StandardOutput),
            errors.CollectAsync(process.StandardError));
        Task end = Task.WhenAny(process.WaitForExitAsync(), output.LastLine);
        bool hasEnded = await EndsWithinAsync(end, request.TimeLimit);
        process.Kill(entireProcessTree: true);
        await programs.StopAllAsync();
        await EndsWithinAsync(Task.WhenAll(streams, process.WaitForExitAsync()), TimeForLastOutput);
        return (hasEnded, output.LastLine.IsCompleted) switch
        {
            (false, _) => new TimedOut(output.Text, errors.Text),
            (true, true) => new CutShort(output.Text, errors.Text),
            (true, false) => new Finished(process.ExitCode, output.Text, errors.Text),
        };
    }

    public static Task<ProcessOutcome> RunToFirstLineAsync(ProcessRequest request) => RunAsync(request, _ => true);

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

    private static async Task WriteInputAsync(StreamWriter input, string text)
    {
        try
        {
            await using (input)
            {
                await input.WriteAsync(text);
            }
        }
        catch (IOException)
        {
            // The program ended without reading all of its input: its exit code and output say why.
        }
    }

    private static async Task<bool> EndsWithinAsync(Task task, TimeSpan limit)
    {
        using CancellationTokenSource stopDelay = new CancellationTokenSource();
        Task first = await Task.WhenAny(task, Task.Delay(limit, stopDelay.Token));
        await stopDelay.CancelAsync();
        await first;
        return first == task;
    }

    private sealed class StreamCollector(Func<string, bool> isLastLine)
    {
        private const int BufferLength = 4096;

        private readonly TaskCompletionSource _lastLine =
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly StringBuilder _text = new StringBuilder();

        private readonly StringBuilder _openLine = new StringBuilder();

        private readonly Lock _lock = new Lock();

        public Task LastLine => _lastLine.Task;

        public string Text
        {
            get
            {
                lock (_lock)
                {
                    return _text.ToString();
                }
            }
        }

        public async Task CollectAsync(StreamReader reader)
        {
            char[] buffer = new char[BufferLength];
            int count = await reader.ReadAsync(buffer);
            while (count > 0)
            {
                Append(buffer.AsSpan(0, count));
                count = await reader.ReadAsync(buffer);
            }
        }

        private void Append(ReadOnlySpan<char> part)
        {
            lock (_lock)
            {
                _text.Append(part);
            }

            ReadOnlySpan<char> rest = part;
            while (rest.IndexOf('\n') is int end and >= 0)
            {
                _openLine.Append(rest[..end]);
                EndLine();
                rest = rest[(end + 1)..];
            }

            _openLine.Append(rest);
        }

        private void EndLine()
        {
            bool isLast = isLastLine(_openLine.ToString());
            _openLine.Clear();
            if (isLast)
            {
                _lastLine.TrySetResult();
            }
        }
    }
}

public sealed record ProcessRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, string> Environment,
    string Folder,
    string Input,
    TimeSpan TimeLimit);

public abstract record ProcessOutcome(string Output, string Errors);

public sealed record Finished(int ExitCode, string Output, string Errors) : ProcessOutcome(Output, Errors);

public sealed record TimedOut(string Output, string Errors) : ProcessOutcome(Output, Errors);

public sealed record CutShort(string Output, string Errors) : ProcessOutcome(Output, Errors);

public sealed record NotStarted(string Reason) : ProcessOutcome(Output: "", Errors: Reason);
