using System.Text;

namespace ModelBench.Sessions;

internal sealed class StreamCollector(Func<string, bool> isLastLine, OutputBudget budget)
{
    private const int BufferLength = 4096;

    private readonly TaskCompletionSource _lastLine =
        new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly StringBuilder _text = new StringBuilder();

    private readonly Lock _lock = new Lock();

    private int _lineStart;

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
        ReadOnlySpan<char> kept = part[..budget.Take(part.Length)];
        int position = _text.Length;
        lock (_lock)
        {
            _text.Append(kept);
        }

        ReadOnlySpan<char> rest = kept;
        while (rest.IndexOf('\n') is int end and >= 0)
        {
            EndLine(position + end);
            position += end + 1;
            rest = rest[(end + 1)..];
        }
    }

    private void EndLine(int end)
    {
        bool isLast = isLastLine(_text.ToString(_lineStart, end - _lineStart));
        _lineStart = end + 1;
        if (isLast)
        {
            _lastLine.TrySetResult();
        }
    }
}
