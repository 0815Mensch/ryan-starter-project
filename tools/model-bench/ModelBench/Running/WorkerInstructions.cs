namespace ModelBench.Running;

public static class WorkerInstructions
{
    public const string FileName = "AGENTS.md";

    private const string MasterStartPrefix = "\"Start as master session";

    private const string FirstSessionPrefix = "## First session";

    private const string SectionPrefix = "## ";

    private const string LastLinePrefix = "Your last turn ends with one line";

    private const string AskedLastLine = "Your last turn ends as your first message asks, and nothing follows it.";

    private const string LineEnd = "\n";

    private const string WindowsLineEnd = "\r\n";

    public static string ReadFrom(string file) => Strip(File.ReadAllText(file));

    public static void CopyTo(string source, string target) => File.WriteAllText(target, ReadFrom(source));

    public static string Strip(string text)
    {
        string[] lines = text.Replace(WindowsLineEnd, LineEnd, StringComparison.Ordinal).Split(LineEnd);
        ReplaceLastLineSentence(lines);
        bool[] removed = new bool[lines.Length];
        RemoveStartLine(lines, removed);
        RemoveFirstSession(lines, removed);
        return string.Join(LineEnd, lines.Where((_, index) => !removed[index]));
    }

    private static void RemoveStartLine(string[] lines, bool[] removed)
    {
        int[] starts = FindLines(lines, MasterStartPrefix);
        if (starts.Length != 1)
        {
            throw Refuse($"exactly one line that starts with {MasterStartPrefix}", starts.Length);
        }

        int start = starts[0];
        removed[start] = true;
        if (start + 1 < lines.Length && lines[start + 1].Length == 0)
        {
            removed[start + 1] = true;
        }
    }

    // The first message of a writer or reviewer names its own last line, which the file's must not contradict.
    private static void ReplaceLastLineSentence(string[] lines)
    {
        int[] holders =
        [
            .. Enumerable.Range(0, lines.Length)
                .Where(index => lines[index].Contains(LastLinePrefix, StringComparison.Ordinal)),
        ];
        if (holders.Length != 1)
        {
            throw Refuse($"exactly one line with \"{LastLinePrefix}\"", holders.Length);
        }

        string line = lines[holders[0]];
        lines[holders[0]] = line[..line.IndexOf(LastLinePrefix, StringComparison.Ordinal)] + AskedLastLine;
    }

    private static void RemoveFirstSession(string[] lines, bool[] removed)
    {
        int[] headings = FindLines(lines, FirstSessionPrefix);
        if (headings.Length > 1)
        {
            throw Refuse($"at most one section that starts with {FirstSessionPrefix}", headings.Length);
        }

        if (headings.Length == 1)
        {
            int end = EndOfSection(lines, headings[0]);
            for (int index = headings[0]; index < end; index++)
            {
                removed[index] = true;
            }
        }
    }

    private static int EndOfSection(string[] lines, int heading)
    {
        int end = heading + 1;
        while (end < lines.Length && !lines[end].StartsWith(SectionPrefix, StringComparison.Ordinal))
        {
            end++;
        }

        return end;
    }

    private static int[] FindLines(string[] lines, string prefix) =>
        [.. Enumerable.Range(0, lines.Length)
            .Where(index => lines[index].StartsWith(prefix, StringComparison.Ordinal))];

    private static InvalidOperationException Refuse(string requirement, int found) =>
        new InvalidOperationException(
            $"{FileName} must have {requirement}, found {found}. "
            + $"Update {nameof(WorkerInstructions)} to the file's new wording.");
}
