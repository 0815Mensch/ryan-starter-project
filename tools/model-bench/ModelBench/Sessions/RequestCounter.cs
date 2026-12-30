namespace ModelBench.Sessions;

public sealed class RequestCounter(int cap)
{
    private readonly HashSet<string> _answers = new HashSet<string>(StringComparer.Ordinal);

    public bool AddAndCheckCap(string outputLine)
    {
        _answers.UnionWith(Transcript.Read(outputLine).Messages.Select(message => message.Id));
        return _answers.Count > cap;
    }
}
