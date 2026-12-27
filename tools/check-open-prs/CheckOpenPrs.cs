#:property PublishAot=false
#:property RestoreLockedMode=true
#:property UsesSharedTools=true
#:property SharedHash=643fca1e2444
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace Tools;

internal static class CheckOpenPrs
{
    private const int ShownLines = 15;
    private const string MainRef = $"refs/remotes/{GitHub.Remote}/main";
    private const string LogExtension = ".log";

    public static int Main()
    {
        try
        {
            return CheckAll();
        }
        catch (Exception failure) when (failure is InvalidOperationException or Win32Exception or JsonException)
        {
            Console.WriteLine(failure.Message);
            return 1;
        }
    }

    private static int CheckAll()
    {
        ProgramRun.ReadOutput("git", "fetch", "-q", GitHub.Remote, $"+refs/heads/main:{MainRef}");
        string mainCommit = ProgramRun.ReadOutput("git", "rev-parse", MainRef).Trim();
        string repository = GitHub.FindRepository();
        List<PullRequest> pullRequests = ReadOpenPullRequests(repository);
        string folder = Directory.CreateTempSubdirectory("check-open-prs-").FullName;
        int checkedCount = 0;
        int failedCount = 0;
        foreach (PullRequest pullRequest in pullRequests.Where(pullRequest => !pullRequest.IsDraft))
        {
            if (pullRequest.IsFork)
            {
                Console.WriteLine($"#{pullRequest.Number} skipped: from a fork");
                continue;
            }

            checkedCount++;
            failedCount += CheckAndReport(pullRequest, repository, mainCommit, folder) == Outcome.Failed ? 1 : 0;
        }

        DeleteUnlessItHoldsLogs(folder);
        string summary = failedCount == 0 ? "all pass" : $"{failedCount} failed";
        Console.WriteLine(
            $"Checked {checkedCount} of the open pull requests against main {mainCommit[..GitHub.ShortCommitLength]}:"
            + $" {summary}.");
        return failedCount == 0 ? 0 : 1;
    }

    private static Outcome CheckAndReport(
        PullRequest pullRequest,
        string repository,
        string mainCommit,
        string folder)
    {
        List<string> comments = PullRequestComments.ReadTrusted(repository, pullRequest.Number);
        CheckResult check = FetchAndCheck(pullRequest, mainCommit, folder);
        Console.WriteLine(Describe(pullRequest, check, comments));
        return check.Verdict.Outcome;
    }

    private static string Describe(PullRequest pullRequest, CheckResult check, List<string> comments)
    {
        string commit = check.Commit;
        bool isReviewFound = PullRequestComments.AnyNamesCommit(comments.Where(PullRequestComments.IsReview), commit);
        bool isProofFound = PullRequestComments.AnyNamesCommit(comments.Where(PullRequestComments.IsProof), commit);
        string state = check.Verdict.Outcome.ToString().ToLowerInvariant();
        string line = $"#{pullRequest.Number} {commit[..GitHub.ShortCommitLength]} check:{state}"
            + $" review:{FormatYesOrNo(isReviewFound)} proof:{FormatYesOrNo(isProofFound)}";
        return string.Join(" ", line, check.Verdict.Report).TrimEnd();
    }

    private static string FormatYesOrNo(bool isFound) => isFound ? "yes" : "no";

    private static List<PullRequest> ReadOpenPullRequests(string repository) =>
        GitHub.ReadList(
                GitHub.BuildApiPath(repository: repository, resource: "pulls?state=open"),
                findItems: page => page)
            .Select(ReadPullRequest)
            .ToList();

    private static PullRequest ReadPullRequest(JsonElement pullRequest) => new PullRequest(
        Number: pullRequest.GetProperty("number").GetInt32(),
        HeadCommit: GitHub.ReadText(pullRequest.GetProperty("head"), "sha"),
        IsDraft: pullRequest.GetProperty("draft").GetBoolean(),
        IsFork: IsFromFork(pullRequest));

    private static bool IsFromFork(JsonElement pullRequest)
    {
        JsonElement head = pullRequest.GetProperty("head").GetProperty("repo");
        JsonElement target = pullRequest.GetProperty("base").GetProperty("repo");
        return head.ValueKind == JsonValueKind.Null
            || !string.Equals(
                head.GetProperty("full_name").GetString(),
                target.GetProperty("full_name").GetString(),
                StringComparison.OrdinalIgnoreCase);
    }

    private static CheckResult FetchAndCheck(PullRequest pullRequest, string mainCommit, string folder)
    {
        string pullRef = $"refs/pull/{pullRequest.Number}/head";
        ProgramRun fetch = ProgramRun.Start("git", "fetch", "-q", GitHub.Remote, pullRef);
        if (fetch.ExitCode != 0)
        {
            return new CheckResult(pullRequest.HeadCommit, Fail($"could not be fetched: {fetch.FirstErrorLine}"));
        }

        // The commit that is checked is the one named here, even if the pull request moved on since it was listed.
        string commit = ProgramRun.ReadOutput("git", "rev-parse", "FETCH_HEAD").Trim();
        string tree = Path.Combine(folder, "tree");
        ProgramRun.ReadOutput("git", "worktree", "add", "-q", "--detach", tree, commit);
        try
        {
            Verdict taken = TakeMain(tree, mainCommit);
            string log = Path.Combine(folder, $"{pullRequest.Number}{LogExtension}");
            return new CheckResult(commit, taken.Outcome == Outcome.Passed ? RunCheck(tree, log) : taken);
        }
        finally
        {
            ProgramRun.ReadOutput("git", "worktree", "remove", "--force", tree);
        }
    }

    private static Verdict TakeMain(string tree, string mainCommit)
    {
        // Git asks for a name even here, where nothing gets committed.
        ProgramRun merge = ProgramRun.Start(
            "git",
            "-C",
            tree,
            "-c",
            "user.name=check-open-prs",
            "-c",
            "user.email=check-open-prs@localhost",
            "merge",
            "-q",
            "--no-ff",
            "--no-commit",
            mainCommit);
        if (merge.ExitCode == 0)
        {
            return Pass();
        }

        string[] conflicts = ReadConflictingFiles(tree);
        return conflicts.Length > 0
            ? Fail($"conflicts with main: {string.Join(", ", conflicts)}")
            : Fail($"cannot take main: {merge.FirstErrorLine}");
    }

    private static string[] ReadConflictingFiles(string tree) =>
        ProgramRun.ReadOutput(
                "git",
                "-C",
                tree,
                "-c",
                "core.quotePath=false",
                "diff",
                "--name-only",
                "--diff-filter=U")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private static Verdict RunCheck(string tree, string log)
    {
        ProcessStartInfo start = new ProcessStartInfo("sh", ["-c", "exec sh .githooks/check 2>&1"])
        {
            WorkingDirectory = tree,
        };
        ProgramRun check = ProgramRun.Start(start);
        if (check.ExitCode == 0)
        {
            return Pass();
        }

        File.WriteAllText(log, check.Output);
        IEnumerable<string> lastLines = check.Output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')
            .TakeLast(ShownLines);
        return Fail($"fails the check with main, all output in {log}:\n{string.Join("\n", lastLines)}");
    }

    private static void DeleteUnlessItHoldsLogs(string folder)
    {
        if (!Directory.EnumerateFiles(folder, $"*{LogExtension}").Any())
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static Verdict Pass() => new Verdict(Outcome.Passed, "");

    private static Verdict Fail(string report) => new Verdict(Outcome.Failed, report);

    private sealed record PullRequest(int Number, string HeadCommit, bool IsDraft, bool IsFork);

    private enum Outcome
    {
        Passed,
        Failed,
    }

    private sealed record Verdict(Outcome Outcome, string Report);

    private sealed record CheckResult(string Commit, Verdict Verdict);
}
