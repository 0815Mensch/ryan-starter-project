namespace ModelBench;

public sealed record Transcript(
    SessionEnd End,
    IReadOnlyDictionary<string, Usage> Usage,
    bool IsUsageOfThisCallOnly,
    IReadOnlyList<ToolCall> ToolCalls)
{
    public static Transcript Read(IEnumerable<string> lines)
    {
        var reader = new TranscriptReader();
        foreach (var line in lines)
        {
            reader.Add(line);
        }

        return reader.ToTranscript();
    }
}
