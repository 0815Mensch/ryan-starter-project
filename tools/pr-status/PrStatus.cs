#:property PublishAot=false
#:property RestoreLockedMode=true
#:property UsesSharedTools=true
#:property SharedHash=8dc4887448a7
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;

namespace Tools;

internal static class PrStatus
{
    private const int TitleLength = 80;
    private const int PullRequestsAtOnce = 8;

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

    public static int Main(string[] arguments)
    {
        try
        {
            return PullRequestNumbers.Run(arguments, report: Report);
        }
        catch (Exception failure) when (failure is InvalidOperationException or Win32Exception or JsonException)
        {
            Console.WriteLine(failure.Message);
            return 1;
        }
    }

    private static int Report(List<int> numbers)
    {
        string repository = GitHub.FindRepository();
        PullRequestChoice<JsonElement> choice = PullRequestNumbers.Choose(
            listed: GitHub.ReadList(
                GitHub.BuildApiPath(repository: repository, resource: "pulls?state=open"),
                findItems: page => page),
            numbers: numbers,
            readNumber: ReadNumber);
        List<string> lines =
        [
            .. choice.Missing.Select(number => $"#{number} is not an open pull request: not listed"),
            .. SideBySide.Run(
                items: choice.Chosen,
                atOnce: PullRequestsAtOnce,
                work: pullRequest => Describe(repository, pullRequest)),
        ];
        IEnumerable<string> shown = lines.Count == 0 ? [$"No open pull request in {repository}."] : lines;
        Console.Write(string.Concat(shown.Select(line => line + "\n")));
        return choice.Missing.Count == 0 ? 0 : 1;
    }

    private static int ReadNumber(JsonElement pullRequest) => pullRequest.GetProperty("number").GetInt32();

    private static string Describe(string repository, JsonElement pullRequest)
    {
        int number = ReadNumber(pullRequest);
        string commit = GitHub.ReadText(pullRequest.GetProperty("head"), "sha");
        string draft = pullRequest.GetProperty("draft").GetBoolean() ? "draft " : "";
        List<string> comments = PullRequestComments.ReadTrusted(repository, number);
        string review = FindCommentState(comments.Where(PullRequestComments.IsReview), commit);
        string proof = FindCommentState(comments.Where(PullRequestComments.IsProof), commit);
        string mergeable = ReadMergeable(repository, number);
        string checks = SummarizeChecks(repository, commit);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"#{number} {draft}mergeable:{mergeable} checks:{checks}"
            + $" review:{review} proof:{proof} {CleanTitle(GitHub.ReadText(pullRequest, "title"))}");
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
        bool isCompleted = Enum.TryParse(GitHub.ReadText(run, "status"), ignoreCase: true, out RunStatus status)
            && status == RunStatus.Completed;
        if (!isCompleted)
        {
            return CheckState.Running;
        }

        return FailedConclusions.Contains(GitHub.ReadText(run, "conclusion")) ? CheckState.Failed : CheckState.Passed;
    }

    private static CheckState ReadStatusState(JsonElement status) => GitHub.ReadText(status, "state") switch
    {
        "success" => CheckState.Passed,
        "pending" => CheckState.Running,
        _ => CheckState.Failed,
    };

    private static string FindCommentState(IEnumerable<string> comments, string commit)
    {
        List<string> found = comments.ToList();
        if (PullRequestComments.AnyNamesCommit(found, commit))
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
}
