namespace ModelBench;

public sealed class RunTotals
{
    private readonly Dictionary<string, IReadOnlyDictionary<string, Usage>> _sessions = [];

    public int Turns { get; private set; }

    public void Add(Transcript transcript)
    {
        var session = transcript.End.SessionId;
        var before = transcript.IsUsageOfThisCallOnly ? _sessions.GetValueOrDefault(session) : null;
        _sessions[session] = before is null ? transcript.Usage : Sum(before.Concat(transcript.Usage));
        Turns += transcript.End.Turns;
    }

    public IReadOnlyDictionary<string, Usage> ByModel() => Sum(_sessions.Values.SelectMany(session => session));

    private static Dictionary<string, Usage> Sum(IEnumerable<KeyValuePair<string, Usage>> usages) => usages
        .GroupBy(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => group.Aggregate(Usage.None, (sum, usage) => sum + usage));
}
