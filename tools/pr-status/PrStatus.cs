#:property PublishAot=false
#:property RestoreLockedMode=true
#:property UsesSharedTools=true
#:property SharedHash=1306023dc8ce
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tools;

internal static partial class PrStatus
{
    private const int TitleLength = 80;
    private const int PullRequestsAtOnce = 8;

    private static readonly string[] TrustedAuthors = ["OWNER", "MEMBER", "COLLABORATOR"];
    private static readonly string[] FailedConclusions =
        ["failure", "cancelled", "timed_out", "action_required", "startup_failure", "stale"];

    private enum CheckState
    {
        Passed,
        Running,
        Failed,
    }

    private enum RunStatus
    {
        Unfinished,
        Completed,
    }

    public static int Main()
    {
        try
        {
            Console.Write(DescribeOpenPullRequests());
            return 0;
        }
        catch (Exception failure) when (failure is InvalidOperationException or Win32Exception or JsonException)
        {
            Console.WriteLine(failure.Message);
            return 1;
        }
    }

    private static string DescribeOpenPullRequests()
    {
        string repository = GitHub.FindRepository();
        List<JsonElement> pullRequests =
            GitHub.ReadList(
                GitHub.BuildApiPath(repository: repository, resource: "pulls?state=open"),
                findItems: page => page);
        IEnumerable<string> lines = pullRequests.Count == 0
            ? [$"No open pull request in {repository}."]
            : SideBySide.Run(
                    items: pullRequests,
                    atOnce: PullRequestsAtOnce,
                    work: pullRequest => Describe(repository, pullRequest))
                .ToList();
        return string.Concat(lines.Select(line => line + "\n"));
    }

    private static string Describe(string repository, JsonElement pullRequest)
    {
        int number = pullRequest.GetProperty("number").GetInt32();
        string commit = ReadText(pullRequest.GetProperty("head"), "sha");
        string draft = pullRequest.GetProperty("draft").GetBoolean() ? "draft " : "";
        List<string> comments = ReadTrustedComments(repository, number);
        string review = FindCommentState(comments.Where(IsReview), commit);
        string proof = FindCommentState(comments.Where(IsProof), commit);
        string mergeable = ReadMergeable(repository, number);
        string checks = SummarizeChecks(repository, commit);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"#{number} {draft}mergeable:{mergeable} checks:{checks}"
            + $" review:{review} proof:{proof} {CleanTitle(ReadText(pullRequest, "title"))}");
    }

    private static string ReadMergeable(string repository, int number)
    {
        JsonElement pullRequest = GitHub.Read(GitHub.BuildApiPath(repository: repository, resource: $"pulls/{number}"));
        return pullRequest.GetProperty("mergeable").ValueKind switch
        {
            JsonValueKind.True => "yes",
            JsonValueKind.False => "no",
            _ => "unknown",
        };
    }

    private static string SummarizeChecks(string repository, string commit)
    {
        string path = GitHub.BuildApiPath(repository: repository, resource: $"commits/{commit}");
        List<CheckState> states =
        [
            .. GitHub.ReadList($"{path}/check-runs", findItems: page => page.GetProperty("check_runs"))
                .Select(ReadRunState),
            .. GitHub.ReadList($"{path}/status", findItems: page => page.GetProperty("statuses"))
                .Select(ReadStatusState),
        ];
        return states.Cast<CheckState?>().Max() switch
        {
            null => "none",
            CheckState.Failed => "failed",
            CheckState.Running => "running",
            _ => "passed",
        };
    }

    private static CheckState ReadRunState(JsonElement run)
    {
        bool isCompleted = Enum.TryParse(ReadText(run, "status"), ignoreCase: true, out RunStatus status)
            && status == RunStatus.Completed;
        if (!isCompleted)
        {
            return CheckState.Running;
        }

        return FailedConclusions.Contains(ReadText(run, "conclusion")) ? CheckState.Failed : CheckState.Passed;
    }

    private static CheckState ReadStatusState(JsonElement status) => ReadText(status, "state") switch
    {
        "success" => CheckState.Passed,
        "pending" => CheckState.Running,
        _ => CheckState.Failed,
    };

    private static List<string> ReadTrustedComments(string repository, int number) =>
        GitHub.ReadList(
                GitHub.BuildApiPath(repository: repository, resource: $"issues/{number}/comments"),
                findItems: page => page)
            .Where(comment => TrustedAuthors.Contains(ReadText(comment, "author_association")))
            .Select(comment => ReadText(comment, "body"))
            .ToList();

    private static bool IsReview(string comment) =>
        comment.Contains("review", StringComparison.OrdinalIgnoreCase) && ReviewTableHead().IsMatch(comment);

    private static bool IsProof(string comment) =>
        comment.Contains("Proof of testing", StringComparison.OrdinalIgnoreCase);

    private static string FindCommentState(IEnumerable<string> comments, string commit)
    {
        string shortCommit = commit[..GitHub.ShortCommitLength];
        List<string> found = comments.ToList();
        if (found.Exists(comment => comment.Contains(shortCommit, StringComparison.OrdinalIgnoreCase)))
        {
            return "yes";
        }

        return found.Count > 0 ? "old" : "no";
    }

    private static string CleanTitle(string title)
    {
        string printable = new string(title.Where(IsPrintable).ToArray());
        if (printable.Length <= TitleLength)
        {
            return printable;
        }

        bool splitsPair = char.IsHighSurrogate(printable[TitleLength - 1]);
        return printable[..(splitsPair ? TitleLength - 1 : TitleLength)];
    }

    private static bool IsPrintable(char character) => char.GetUnicodeCategory(character) is not
        (UnicodeCategory.Control
        or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator
        or UnicodeCategory.ParagraphSeparator);

    private static string ReadText(JsonElement element, string property) =>
        element.GetProperty(property).GetString() ?? "";

    [GeneratedRegex(
        @"^[ \t]*\|[ \t]*(Criterion|#|number)[ \t]*\|.*\n[ \t]*\|[ \t]*:?-",
        RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex ReviewTableHead();
}
