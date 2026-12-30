namespace ModelBench.Sessions;

public sealed class RequestCounter(int cap)
{
    private readonly HashSet<string> _answers = new HashSet<string>(StringComparer.Ordinal);

    private int _compactions;

    public bool AddAndCheckCap(string outputLine)
    {
        Transcript added = Transcript.Read(outputLine);
        _answers.UnionWith(added.Messages.Select(message => message.Id));
        _compactions += added.Compactions;
        return _answers.Count + _compactions > cap;
    }
}
