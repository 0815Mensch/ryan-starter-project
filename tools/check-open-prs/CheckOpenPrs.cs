#:property PublishAot=false
#:property RestoreLockedMode=true
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace Tools;

internal static class CheckOpenPrs
{
    private const int PageSize = 100;
    private const int ShortCommitLength = 7;
    private const int ShownLines = 15;
    private const string Remote = "origin";
    private const string MainRef = $"refs/remotes/{Remote}/main";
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
        Run("git", "fetch", "-q", Remote, $"+refs/heads/main:{MainRef}");
        string mainCommit = Run("git", "rev-parse", MainRef).Trim();
        List<PullRequest> pullRequests = ReadOpenPullRequests(FindRepository());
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
            if (FetchAndCheck(pullRequest.Number, mainCommit, folder) is Failed failure)
            {
                failedCount++;
                Console.WriteLine($"#{pullRequest.Number} {failure.Report}");
            }
        }

        DeleteUnlessItHoldsLogs(folder);
        string summary = failedCount == 0 ? "all pass" : $"{failedCount} failed";
        Console.WriteLine(
            $"Checked {checkedCount} of the open pull requests against main {mainCommit[..ShortCommitLength]}:"
            + $" {summary}.");
        return failedCount == 0 ? 0 : 1;
    }

    private static string FindRepository()
    {
        string url = Run("git", "remote", "get-url", Remote).Trim().TrimEnd('/');
        string[] parts = url.Replace(':', '/').Split('/');
        if (parts.Length < 2)
        {
            throw new InvalidOperationException($"Cannot read the repository from the origin address {url}.");
        }

        string name = parts[^1].EndsWith(".git", StringComparison.Ordinal) ? parts[^1][..^4] : parts[^1];
        return $"{parts[^2]}/{name}";
    }

    private static List<PullRequest> ReadOpenPullRequests(string repository)
    {
        List<PullRequest> all = [];
        int count;
        int page = 1;
        do
        {
            string json = Run("gh", "api", $"repos/{repository}/pulls?state=open&per_page={PageSize}&page={page}");
            using JsonDocument document = JsonDocument.Parse(json);
            List<PullRequest> items = document.RootElement.EnumerateArray().Select(ReadPullRequest).ToList();
            all.AddRange(items);
            count = items.Count;
            page++;
        }
        while (count == PageSize);

        return all;
    }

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
        Outcome fetch = Start("git", "fetch", "-q", Remote, $"refs/pull/{number}/head");
        if (fetch.ExitCode != 0)
        {
            return new Failed($"could not be fetched: {FirstLine(fetch.Errors)}");
        }

        string tree = Path.Combine(folder, "tree");
        Run("git", "worktree", "add", "-q", "--detach", tree, "FETCH_HEAD");
        try
        {
            ICheckResult taken = TakeMain(tree, mainCommit);
            return taken is Passed ? RunCheck(tree, Path.Combine(folder, $"{number}{LogExtension}")) : taken;
        }
        finally
        {
            Run("git", "worktree", "remove", "--force", tree);
        }
    }

    private static ICheckResult TakeMain(string tree, string mainCommit)
    {
        // Git asks for a name even here, where nothing gets committed.
        Outcome merge = Start(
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

        string names = Run("git", "-C", tree, "-c", "core.quotePath=false", "diff", "--name-only", "--diff-filter=U");
        string[] conflicts = names.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return conflicts.Length > 0
            ? new Failed($"conflicts with main: {string.Join(", ", conflicts)}")
            : new Failed($"cannot take main: {FirstLine(merge.Errors)}");
    }

    private static ICheckResult RunCheck(string tree, string log)
    {
        ProcessStartInfo start = new ProcessStartInfo("sh", ["-c", "exec sh .githooks/check 2>&1"])
        {
            WorkingDirectory = tree,
        };
        Outcome check = Start(start);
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

    private static string Run(string program, params string[] arguments)
    {
        Outcome outcome = Start(program, arguments);
        return outcome.ExitCode == 0
            ? outcome.Output
            : throw new InvalidOperationException($"{program} failed: {FirstLine(outcome.Errors)}");
    }

    private static Outcome Start(string program, params string[] arguments) =>
        Start(new ProcessStartInfo(program, arguments));

    private static Outcome Start(ProcessStartInfo start)
    {
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        using Process process = Process.Start(start)
            ?? throw new InvalidOperationException($"{start.FileName} did not start.");
        process.StandardInput.Close();
        Task<string> errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return new Outcome(process.ExitCode, output, errors.GetAwaiter().GetResult());
    }

    private static string FirstLine(string text) => text.Trim().Split('\n')[0].Trim();

    private sealed record Outcome(int ExitCode, string Output, string Errors);

    private sealed record PullRequest(int Number, bool IsDraft, bool IsFork);

    private interface ICheckResult;

    private sealed class Passed : ICheckResult;

    private sealed record Failed(string Report) : ICheckResult;
}
