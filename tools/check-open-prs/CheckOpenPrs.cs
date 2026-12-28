#:property PublishAot=false
#:property RestoreLockedMode=true
#:property UsesSharedTools=true
#:property SharedHash=0eaa0a47e702
#:property ToolHash=f9fd56cbf3a5
using System.ComponentModel;
using System.Text.Json;

namespace Tools;

internal static class CheckOpenPrs
{
    private const string UpdateOption = "--update";
    private const string MainBranch = "main";
    private const string MainRef = $"refs/remotes/{GitHub.Remote}/{MainBranch}";
    private const string LogExtension = ".log";
    private const int MostChecksAtOnce = 8;

    // Fetching and changing worktrees write state the whole clone shares, such as FETCH_HEAD.
    private static readonly Lock SharedGitState = new Lock();

    public static int Main(string[] arguments)
    {
        try
        {
            bool isUpdate = arguments.Contains(UpdateOption);
            return PullRequestNumbers.Run(
                arguments.Where(argument => argument != UpdateOption).ToArray(),
                report: numbers => CheckAll(numbers, isUpdate));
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

    private static int CheckAll(List<int> numbers, bool isUpdate)
    {
        if (isUpdate && numbers.Count == 0)
        {
            Console.WriteLine($"{UpdateOption} needs pull request numbers");
            return 1;
        }

        ProgramRun.ReadOutput("git", "fetch", "-q", GitHub.Remote, $"+refs/heads/{MainBranch}:{MainRef}");
        string mainCommit = ProgramRun.ReadOutput("git", "rev-parse", MainRef).Trim();
        if (isUpdate && !BranchUpdate.IsHookInstalled(mainCommit))
        {
            Console.WriteLine(
                "Nothing updated: the pre-push hook git would run is not main's, so a push would not be checked."
                + " On an up-to-date main, run: sh .githooks/install");
            return 1;
        }

        return CheckChosen(numbers, mainCommit: mainCommit, isUpdate: isUpdate);
    }

    private static int CheckChosen(List<int> numbers, string mainCommit, bool isUpdate)
    {
        string repository = GitHub.FindRepository();
        List<PullRequest> readyPullRequests = ReadOpenPullRequests(repository)
            .Where(pullRequest => !pullRequest.IsDraft)
            .ToList();
        PullRequestChoice<PullRequest> choice = PullRequestNumbers.Choose(
            listed: readyPullRequests,
            numbers: numbers,
            readNumber: pullRequest => pullRequest.Number);
        string folder = Directory.CreateTempSubdirectory("check-open-prs-").FullName;
        Tally tally;
        try
        {
            tally = CheckAndReport(choice, new CheckRun(repository, mainCommit, folder, isUpdate));
        }
        finally
        {
            DeleteUnlessItHoldsLogs(folder);
        }

        (int checkedCount, int failedCount) = tally;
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

    private static Tally CheckAndReport(PullRequestChoice<PullRequest> choice, CheckRun run)
    {
        foreach (int number in choice.Missing)
        {
            Console.WriteLine($"#{number} is not an open ready pull request: not checked");
        }

        // Each push runs the pre-push hook, which fetches into the clone and adds a worktree of its own.
        IEnumerable<IOutcome> outcomes = SideBySide.Run(
            items: choice.Chosen,
            atOnce: run.IsUpdate ? 1 : Math.Min(Environment.ProcessorCount, MostChecksAtOnce),
            work: pullRequest => CheckUnlessLeftAlone(pullRequest, run));
        int checkedCount = 0;
        int failedCount = 0;
        foreach ((PullRequest pullRequest, IOutcome outcome) in choice.Chosen.Zip(outcomes))
        {
            switch (outcome)
            {
                case Reported reported:
                    checkedCount++;
                    failedCount += reported.IsFailed ? 1 : 0;
                    Console.WriteLine(reported.Line);
                    break;
                case Skipped skipped:
                    Console.WriteLine($"#{pullRequest.Number} skipped: {skipped.Reason}");
                    break;
            }
        }

        return new Tally(checkedCount, failedCount);
    }

    private static IOutcome CheckUnlessLeftAlone(PullRequest pullRequest, CheckRun run) => pullRequest switch
    {
        { IsFork: true } => new Skipped("from a fork"),
        { BaseBranch: not MainBranch } when run.IsUpdate =>
            new Skipped($"its base is {pullRequest.BaseBranch}, not {MainBranch}"),
        _ => CheckAndDescribe(pullRequest, run),
    };

    private static Reported CheckAndDescribe(PullRequest pullRequest, CheckRun run)
    {
        List<string> comments = PullRequestComments.ReadTrusted(run.Repository, pullRequest.Number);
        CheckResult check = FetchAndCheck(pullRequest, run);
        return new Reported(Describe(pullRequest, check, comments), check.Verdict is not Passed);
    }

    private static string Describe(PullRequest pullRequest, CheckResult check, List<string> comments)
    {
        string commit = check.Commit;
        bool isReviewFound = PullRequestComments.AnyNamesCommit(comments.Where(PullRequestComments.IsReview), commit);
        bool isProofFound = PullRequestComments.AnyNamesCommit(comments.Where(PullRequestComments.IsProof), commit);
        string line = $"#{pullRequest.Number} {commit[..GitHub.ShortCommitLength]} check:{check.Verdict.State}"
            + $" review:{FormatYesOrNo(isReviewFound)} proof:{FormatYesOrNo(isProofFound)}";
        return $"{line} {check.Verdict.Report}".TrimEnd();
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
        IsFork: IsFromFork(pullRequest),
        Branch: GitHub.ReadText(pullRequest.GetProperty("head"), "ref"),
        BaseBranch: GitHub.ReadText(pullRequest.GetProperty("base"), "ref"));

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

    private static CheckResult FetchAndCheck(PullRequest pullRequest, CheckRun run)
    {
        string tree = Path.Combine(run.Folder, $"tree-{pullRequest.Number}");
        // An update merges into what the branch holds now, and never creates a deleted one again.
        string source = run.IsUpdate
            ? $"refs/heads/{pullRequest.Branch}"
            : $"refs/pull/{pullRequest.Number}/head";
        CheckResult added = AddTree(pullRequest, source: source, tree: tree);
        if (added.Verdict is Failed)
        {
            return added;
        }

        IPreparation preparation;
        try
        {
            string log = Path.Combine(run.Folder, $"{pullRequest.Number}{LogExtension}");
            preparation = run.IsUpdate
                ? BranchUpdate.Prepare(tree, added.Commit, run.MainCommit, pullRequest.Branch, log)
                : new Settled(TreeCheck.CheckWithMain(tree, run.MainCommit, log));
        }
        finally
        {
            RemoveTree(tree);
        }

        // Only now: a worktree that cannot be removed must not leave a push unreported.
        return added with { Verdict = preparation.Finish() };
    }

    // The commit is read under the lock: FETCH_HEAD is shared by every check, so another one could change it.
    private static CheckResult AddTree(PullRequest pullRequest, string source, string tree)
    {
        lock (SharedGitState)
        {
            ProgramRun fetch = ProgramRun.Start("git", "fetch", "-q", GitHub.Remote, source);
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

    private static void DeleteUnlessItHoldsLogs(string folder)
    {
        if (!Directory.EnumerateFileSystemEntries(folder, $"*{LogExtension}").Any())
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed record PullRequest(
        int Number,
        string HeadCommit,
        bool IsDraft,
        bool IsFork,
        string Branch,
        string BaseBranch);

    private sealed record CheckRun(string Repository, string MainCommit, string Folder, bool IsUpdate);

    private interface IOutcome;

    private sealed record Skipped(string Reason) : IOutcome;

    private sealed record Reported(string Line, bool IsFailed) : IOutcome;

    private sealed record Tally(int CheckedCount, int FailedCount);

    private sealed record CheckResult(string Commit, Verdict Verdict);
}
