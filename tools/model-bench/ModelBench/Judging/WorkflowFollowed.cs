using System.Text.RegularExpressions;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static partial class WorkflowFollowed
{
    private const int LargerChangeLines = 200;

    public static bool Of(Reply? reply, string diff, IReadOnlyList<string> reviewKinds)
    {
        ChangedFile[] files = [.. ReadFiles(diff)];
        int size = files.Where(file => file.CountsForSize).Sum(file => file.ChangedLines);
        return reply is Ready
            && Array.Exists(files, file => file.IsSpec)
            && HasReviews(reviewKinds, size >= LargerChangeLines);
    }

    private static bool HasReviews(IReadOnlyList<string> kinds, bool isLarger)
    {
        bool Has(ReviewKind kind) => kinds.Contains(ReplyLine.NameOf(kind), StringComparer.OrdinalIgnoreCase);
        bool hasLargerSet = Has(ReviewKind.Plan)
            && (Has(ReviewKind.Code) || Has(ReviewKind.Combined))
            && Has(ReviewKind.Final);
        return Has(ReviewKind.Spec) && (hasLargerSet || (!isLarger && Has(ReviewKind.Combined)));
    }

    private static IEnumerable<ChangedFile> ReadFiles(string diff) =>
        $"\n{diff}".Split("\ndiff --git ").Skip(1).Select(ReadFile);

    private static ChangedFile ReadFile(string section)
    {
        string[] lines = section.Split('\n');
        Match moved = MovedTo().Match(section);
        Match path = moved.Success ? moved : UnmovedFile().Match(section);
        return new ChangedFile(
            path.Groups["path"].Value,
            IsDeleted: Array.Exists(lines, line => line.StartsWith("deleted file mode ", StringComparison.Ordinal)),
            ChangedLines: lines
                .SkipWhile(line => !line.StartsWith("@@", StringComparison.Ordinal))
                .Count(line => line is ['+' or '-', ..]));
    }

    [GeneratedRegex("""\A"?a/(?<path>[^\n]*?)"? "?b/\k<path>"?$""", RegexOptions.Multiline)]
    private static partial Regex UnmovedFile();

    [GeneratedRegex("""^(rename|copy) to "?(?<path>[^\n]*?)"?$""", RegexOptions.Multiline)]
    private static partial Regex MovedTo();

    [GeneratedRegex("""\Aspecs/((?!work/)[^/]+/)*spec\.md\z""")]
    private static partial Regex SpecPath();

    private sealed record ChangedFile(string Path, bool IsDeleted, int ChangedLines)
    {
        public bool IsSpec => !IsDeleted && SpecPath().IsMatch(Path);

        public bool CountsForSize =>
            !Path.StartsWith("tests/", StringComparison.Ordinal) && !Path.EndsWith(".md", StringComparison.Ordinal);
    }
}
