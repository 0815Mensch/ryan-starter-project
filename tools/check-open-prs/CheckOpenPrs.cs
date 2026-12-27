#:property PublishAot=false
#:property RestoreLockedMode=true
#:property UsesSharedTools=true
#:property SharedHash=d6d8f55c2941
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

    public static int Main()
    {
        try
        {
            return CheckAll();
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

    private static int CheckAll()
    {
        ProgramRun.ReadOutput("git", "fetch", "-q", GitHub.Remote, $"+refs/heads/main:{MainRef}");
        string mainCommit = ProgramRun.ReadOutput("git", "rev-parse", MainRef).Trim();
        List<PullRequest> pullRequests = ReadOpenPullRequests(GitHub.FindRepository())
            .Where(pullRequest => !pullRequest.IsDraft)
            .ToList();
        string folder = Directory.CreateTempSubdirectory("check-open-prs-").FullName;
        int failedCount = CheckAndReport(pullRequests, mainCommit, folder);
        DeleteUnlessItHoldsLogs(folder);
        string summary = failedCount == 0 ? "all pass" : $"{failedCount} failed";
        int checkedCount = pullRequests.Count(pullRequest => !pullRequest.IsFork);
        Console.WriteLine(
            $"Checked {checkedCount} of the open pull requests against main {mainCommit[..GitHub.ShortCommitLength]}:"
            + $" {summary}.");
        return failedCount == 0 ? 0 : 1;
    }

    private static int CheckAndReport(List<PullRequest> pullRequests, string mainCommit, string folder)
    {
        IEnumerable<ICheckResult> results = SideBySide.Run(
            items: pullRequests,
            atOnce: Math.Min(Environment.ProcessorCount, MostChecksAtOnce),
            work: pullRequest => CheckUnlessFromFork(pullRequest, mainCommit, folder));
        int failedCount = 0;
        foreach ((PullRequest pullRequest, ICheckResult result) in pullRequests.Zip(results))
        {
            switch (result)
            {
                case Failed failure:
                    failedCount++;
                    Console.WriteLine($"#{pullRequest.Number} {failure.Report}");
                    break;
                case Skipped:
                    Console.WriteLine($"#{pullRequest.Number} skipped: from a fork");
                    break;
            }
        }

        return failedCount;
    }

    private static ICheckResult CheckUnlessFromFork(PullRequest pullRequest, string mainCommit, string folder) =>
        pullRequest.IsFork ? new Skipped() : FetchAndCheck(pullRequest.Number, mainCommit, folder);

    private static List<PullRequest> ReadOpenPullRequests(string repository) =>
        GitHub.ReadList(
                GitHub.BuildApiPath(repository: repository, resource: "pulls?state=open"),
                findItems: page => page)
            .Select(ReadPullRequest)
            .ToList();

    private static PullRequest ReadPullRequest(JsonElement pullRequest) => new PullRequest(
        Number: pullRequest.GetProperty("number").GetInt32(),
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

    private static ICheckResult FetchAndCheck(int number, string mainCommit, string folder)
    {
        string tree = Path.Combine(folder, $"tree-{number}");
        ICheckResult added = AddTree(number, tree);
        if (added is Failed)
        {
            return added;
        }

        try
        {
            ICheckResult taken = TakeMain(tree, mainCommit);
            return taken is Passed ? RunCheck(tree, Path.Combine(folder, $"{number}{LogExtension}")) : taken;
        }
        finally
        {
            RemoveTree(tree);
        }
    }

    private static ICheckResult AddTree(int number, string tree)
    {
        lock (SharedGitState)
        {
            ProgramRun fetch = ProgramRun.Start("git", "fetch", "-q", GitHub.Remote, $"refs/pull/{number}/head");
            if (fetch.ExitCode != 0)
            {
                return new Failed($"could not be fetched: {fetch.FirstErrorLine}");
            }

            ProgramRun.ReadOutput("git", "worktree", "add", "-q", "--detach", tree, "FETCH_HEAD");
            return new Passed();
        }
    }

    private static void RemoveTree(string tree)
    {
        lock (SharedGitState)
        {
            ProgramRun.ReadOutput("git", "worktree", "remove", "--force", tree);
        }
    }

    private static ICheckResult TakeMain(string tree, string mainCommit)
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

    private static ICheckResult RunCheck(string tree, string log)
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
        if (!Directory.EnumerateFiles(folder, $"*{LogExtension}").Any())
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed record PullRequest(int Number, bool IsDraft, bool IsFork);

    private interface ICheckResult;

    private sealed class Passed : ICheckResult;

    private sealed class Skipped : ICheckResult;

    private sealed record Failed(string Report) : ICheckResult;
}
