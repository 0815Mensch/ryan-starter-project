namespace Tools;

internal static class WordForWord
{
    private const string ModifiedStatus = "M";
    private const string RegularFileModePrefix = "100";

    public static FixVerdict Check(GitReader runGit, string from, string to, IReadOnlyList<string> reviews)
    {
        try
        {
            Confirm(runGit, from, to, reviews);
            return new FixVerdict.Confirmed();
        }
        catch (Exception problem) when (problem is FormatException or InvalidOperationException)
        {
            return new FixVerdict.Refused(problem.Message);
        }
    }

    private static void Confirm(GitReader runGit, string from, string to, IReadOnlyList<string> reviews)
    {
        ILookup<string, Proposal> proposals = reviews
            .SelectMany(ReviewProposals.Read)
            .ToLookup(proposal => proposal.Path, StringComparer.Ordinal);
        Dictionary<string, ChangedFile> changed = ReadChanges(runGit, from, to);
        if (changed.Count == 0)
        {
            throw new FormatException("nothing changed");
        }

        string? unchanged = proposals.Select(group => group.Key).FirstOrDefault(path => !changed.ContainsKey(path));
        if (unchanged is not null)
        {
            throw new FormatException($"a diff block names {unchanged}, which did not change");
        }

        foreach ((string path, ChangedFile file) in changed)
        {
            ConfirmFile(runGit, file, proposals[path].ToArray());
        }
    }

    private static Dictionary<string, ChangedFile> ReadChanges(GitReader runGit, string from, string to)
    {
        string listing = runGit(
            input: "",
            "diff",
            "--raw",
            "-z",
            "--no-abbrev",
            "--no-renames",
            "--no-relative",
            "--ignore-submodules=none",
            "--end-of-options",
            from,
            to,
            "--");
        return listing.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Chunk(2)
            .ToDictionary(pair => pair[1], pair => ReadChange(pair[0], pair[1]), StringComparer.Ordinal);
    }

    // An entry of git's raw diff: ":100644 100644 <old id> <new id> M".
    private static ChangedFile ReadChange(string entry, string path) =>
        entry.TrimStart(':').Split(' ') is [string mode, string newMode, string oldId, string newId, ModifiedStatus]
        && mode == newMode
        && mode.StartsWith(RegularFileModePrefix, StringComparison.Ordinal)
            ? new ChangedFile(path, OldId: oldId, NewId: newId)
            : throw new FormatException($"{path} was created, deleted or changed its mode");

    // Comparing object ids refuses whatever reading the file as text loses, such as a byte order mark.
    private static void ConfirmFile(GitReader runGit, ChangedFile file, Proposal[] proposals)
    {
        if (proposals.Length == 0)
        {
            throw new FormatException($"{file.Path} changed, but no diff block names it");
        }

        string expected = Apply(runGit(input: "", "cat-file", "blob", file.OldId), proposals);
        if (runGit(input: expected, "hash-object", "--stdin", "--no-filters").Trim() != file.NewId)
        {
            throw new FormatException($"{file.Path} is not what its diff blocks make of it");
        }
    }

    private static string Apply(string content, Proposal[] proposals)
    {
        string lineEnd = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string[] original = content.Split(lineEnd);
        List<string> lines = [.. original];
        int nextStart = original.Length;
        foreach ((int start, Proposal proposal) in proposals
            .Select(proposal => (Start: FindOnce(original, proposal), Proposal: proposal))
            .OrderByDescending(found => found.Start))
        {
            if (start + proposal.OldLines.Length > nextStart)
            {
                throw new FormatException($"two diff blocks of {proposal.Path} overlap");
            }

            lines.RemoveRange(start, proposal.OldLines.Length);
            lines.InsertRange(start, proposal.NewLines);
            nextStart = start;
        }

        return string.Join(lineEnd, lines);
    }

    private static int FindOnce(string[] lines, Proposal proposal)
    {
        int length = proposal.OldLines.Length;
        int[] starts = Enumerable.Range(0, Math.Max(0, lines.Length - length + 1))
            .Where(start => lines.AsSpan(start, length).SequenceEqual(proposal.OldLines))
            .Take(2)
            .ToArray();
        return starts is [int only]
            ? only
            : throw new FormatException($"the old lines of a diff block are not in {proposal.Path} exactly once");
    }

    private sealed record ChangedFile(string Path, string OldId, string NewId);
}

internal abstract record FixVerdict
{
    public sealed record Confirmed : FixVerdict;

    public sealed record Refused(string Reason) : FixVerdict;
}
