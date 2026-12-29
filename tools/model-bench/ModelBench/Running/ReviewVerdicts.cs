namespace ModelBench.Running;

public static class ReviewVerdicts
{
    private static readonly char[] Decoration = ['*', '_', '`', '.', ' '];

    private static readonly Dictionary<string, ReviewVerdict> Lines =
        new Dictionary<string, ReviewVerdict>(StringComparer.OrdinalIgnoreCase)
        {
            ["Verdict: Clean"] = ReviewVerdict.Clean,
            ["Verdict: Not clean"] = ReviewVerdict.NotClean,
        };

    public static ReviewVerdict Read(string text)
    {
        string lastLine = text.TrimEnd().Split('\n')[^1];
        IEnumerable<string> words = lastLine
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.Trim().Trim(Decoration));
        return Lines.GetValueOrDefault(string.Join(' ', words), ReviewVerdict.Unreadable);
    }
}

public enum ReviewVerdict
{
    None,
    Clean,
    NotClean,
    Unreadable,
}
