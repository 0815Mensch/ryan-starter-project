using System.Text.RegularExpressions;

namespace Tools;

internal static partial class PullRequestComments
{
    private static readonly string[] TrustedAuthors = ["OWNER", "MEMBER", "COLLABORATOR"];

    public static List<string> ReadTrusted(string repository, int number) =>
        GitHub.ReadList(
                GitHub.BuildApiPath(repository: repository, resource: $"issues/{number}/comments"),
                findItems: page => page)
            .Where(comment => TrustedAuthors.Contains(GitHub.ReadText(comment, "author_association")))
            .Select(comment => GitHub.ReadText(comment, "body"))
            .ToList();

    public static bool IsReview(string comment) =>
        comment.Contains("review", StringComparison.OrdinalIgnoreCase) && ReviewTableHead().IsMatch(comment);

    public static bool IsProof(string comment) =>
        comment.Contains("Proof of testing", StringComparison.OrdinalIgnoreCase);

    public static bool AnyNamesCommit(IEnumerable<string> comments, string commit)
    {
        string shortCommit = commit[..GitHub.ShortCommitLength];
        return comments.Any(comment => comment.Contains(shortCommit, StringComparison.OrdinalIgnoreCase));
    }

    [GeneratedRegex(
        @"^[ \t]*\|[ \t]*(Criterion|#|number)[ \t]*\|.*\n[ \t]*\|[ \t]*:?-",
        RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex ReviewTableHead();
}
