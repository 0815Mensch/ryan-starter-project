#:property PublishAot=false
#:property RestoreLockedMode=true
#:property UsesSharedTools=true
#:property SharedHash=0eaa0a47e702
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace Tools;

internal static class CheckOpenPrs
{
    private const int ShownLines = 15;
    private const string MainRef = $"refs/remotes/{GitHub.Remote}/main";
    private const string LogExtension = ".log";
    private const int MostChecksAtOnce = 8;

    // Fetching and changing worktrees write state the whole clone shares, such as FETCH_HEAD.
    private static readonly Lock SharedGitState = new Lock();

    public static int Main(string[] arguments)
    {
        try
        {
            return PullRequestNumbers.Run(arguments, report: CheckAll);
        }
        catch (Exception failure) when (IsFromAProgram(failure) || IsFromAFile(failure))
        {
            Console.WriteLine(failure.Message);
            return 1;
        }
    }

    private static bool IsFromAProgram(Exception failure) =>
        failure is InvalidOperationException or Win32Exception or JsonException;

    private static bool IsFromAFile(Exception failure) => failure is IOException or UnauthorizedAccessException;

    private static int CheckAll(List<int> numbers)
    {
        ProgramRun.ReadOutput("git", "fetch", "-q", GitHub.Remote, $"+refs/heads/main:{MainRef}");
        string mainCommit = ProgramRun.ReadOutput("git", "rev-parse", MainRef).Trim();
        string repository = GitHub.FindRepository();
        List<PullRequest> readyPullRequests = ReadOpenPullRequests(repository)
            .Where(pullRequest => !pullRequest.IsDraft)
            .ToList();
        PullRequestChoice<PullRequest> choice = PullRequestNumbers.Choose(
            listed: readyPullRequests,
            numbers: numbers,
            readNumber: pullRequest => pullRequest.Number);
        string folder = Directory.CreateTempSubdirectory("check-open-prs-").FullName;
        int failedCount;
        try
        {
            failedCount = CheckAndReport(choice, repository: repository, mainCommit: mainCommit, folder: folder);
        }
        finally
        {
            DeleteUnlessItHoldsLogs(folder);
        }

        int checkedCount = choice.Chosen.Count(pullRequest => !pullRequest.IsFork);
        int missingCount = choice.Missing.Count;
        Console.WriteLine(
            $"Checked {checkedCount} of the open pull requests against main {mainCommit[..GitHub.ShortCommitLength]}:"
            + $" {Summarize(failedCount, missingCount)}.");
        return failedCount == 0 && missingCount == 0 ? 0 : 1;
    }

    private static string Summarize(int failedCount, int missingCount) => (failedCount, missingCount) switch
    {
        (0, 0) => "all pass",
        (_, 0) => $"{failedCount} failed",
        (0, _) => $"{missingCount} not checked",
        _ => $"{failedCount} failed, {missingCount} not checked",
    };

    private static int CheckAndReport(
        PullRequestChoice<PullRequest> choice,
        string repository,
        string mainCommit,
        string folder)
    {
        foreach (int number in choice.Missing)
        {
            Console.WriteLine($"#{number} is not an open ready pull request: not checked");
        }

        IEnumerable<IOutcome> outcomes = SideBySide.Run(
            items: choice.Chosen,
            atOnce: Math.Min(Environment.ProcessorCount, MostChecksAtOnce),
            work: pullRequest => CheckUnlessFromFork(pullRequest, repository, mainCommit, folder));
        int failedCount = 0;
        foreach ((PullRequest pullRequest, IOutcome outcome) in choice.Chosen.Zip(outcomes))
        {
            switch (outcome)
            {
                case Reported reported:
                    failedCount += reported.IsFailed ? 1 : 0;
                    Console.WriteLine(reported.Line);
                    break;
                case Skipped:
                    Console.WriteLine($"#{pullRequest.Number} skipped: from a fork");
                    break;
            }
        }

        return failedCount;
    }

    private static IOutcome CheckUnlessFromFork(
        PullRequest pullRequest,
        string repository,
        string mainCommit,
        string folder) =>
        pullRequest.IsFork ? new Skipped() : CheckAndDescribe(pullRequest, repository, mainCommit, folder);

    private static Reported CheckAndDescribe(
        PullRequest pullRequest,
        string repository,
        string mainCommit,
        string folder)
    {
        List<string> comments = PullRequestComments.ReadTrusted(repository, pullRequest.Number);
        CheckResult check = FetchAndCheck(pullRequest, mainCommit: mainCommit, folder: folder);
        return new Reported(Describe(pullRequest, check, comments), check.Verdict is Failed);
    }

    private static string Describe(PullRequest pullRequest, CheckResult check, List<string> comments)
    {
        string commit = check.Commit;
        bool isReviewFound = PullRequestComments.AnyNamesCommit(comments.Where(PullRequestComments.IsReview), commit);
        bool isProofFound = PullRequestComments.AnyNamesCommit(comments.Where(PullRequestComments.IsProof), commit);
        string line = $"#{pullRequest.Number} {commit[..GitHub.ShortCommitLength]} check:{check.Verdict.State}"
            + $" review:{FormatYesOrNo(isReviewFound)} proof:{FormatYesOrNo(isProofFound)}";
        return check.Verdict is Failed failed ? $"{line} {failed.Report}".TrimEnd() : line;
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
        string tree = Path.Combine(folder, $"tree-{pullRequest.Number}");
        CheckResult added = AddTree(pullRequest, tree);
        if (added.Verdict is Failed)
        {
            return added;
        }

        try
        {
            Verdict taken = TakeMain(tree, mainCommit);
            string log = Path.Combine(folder, $"{pullRequest.Number}{LogExtension}");
            return new CheckResult(added.Commit, taken is Passed ? RunCheck(tree, log) : taken);
        }
        finally
        {
            RemoveTree(tree);
        }
    }

    // The commit is read under the lock: FETCH_HEAD is shared by every check, so another one could change it.
    private static CheckResult AddTree(PullRequest pullRequest, string tree)
    {
        lock (SharedGitState)
        {
            ProgramRun fetch = ProgramRun.Start(
                "git",
                "fetch",
                "-q",
                GitHub.Remote,
                $"refs/pull/{pullRequest.Number}/head");
            if (fetch.ExitCode != 0)
            {
                return new CheckResult(
                    pullRequest.HeadCommit,
                    new Failed($"could not be fetched: {fetch.FirstErrorLine}"));
            }

            string commit = ProgramRun.ReadOutput("git", "rev-parse", "FETCH_HEAD").Trim();
            ProgramRun.ReadOutput("git", "worktree", "add", "-q", "--detach", tree, commit);
            return new CheckResult(commit, new Passed());
        }
    }

    private static void RemoveTree(string tree)
    {
        lock (SharedGitState)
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
            return new Passed();
        }

        string[] conflicts = ReadConflictingFiles(tree);
        return conflicts.Length > 0
            ? new Failed($"conflicts with main: {string.Join(", ", conflicts)}")
            : new Failed($"cannot take main: {merge.FirstErrorLine}");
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
            return new Passed();
        }

        File.WriteAllText(log, check.Output);
        IEnumerable<string> lastLines = check.Output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')
            .TakeLast(ShownLines);
        return new Failed($"fails the check with main, all output in {log}:\n{string.Join("\n", lastLines)}");
    }

    private static void DeleteUnlessItHoldsLogs(string folder)
    {
        if (!Directory.EnumerateFileSystemEntries(folder, $"*{LogExtension}").Any())
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed record PullRequest(int Number, string HeadCommit, bool IsDraft, bool IsFork);

    private interface IOutcome;

    private sealed class Skipped : IOutcome;

    private sealed record Reported(string Line, bool IsFailed) : IOutcome;

    private abstract record Verdict(string State);

    private sealed record Passed() : Verdict(State: "passed");

    private sealed record Failed(string Report) : Verdict(State: "failed");

    private sealed record CheckResult(string Commit, Verdict Verdict);
}
