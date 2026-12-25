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
        Run("git", "fetch", "-q", "origin", "+refs/heads/main:refs/remotes/origin/main");
        string mainCommit = Run("git", "rev-parse", "refs/remotes/origin/main").Trim();
        List<JsonElement> pullRequests = ReadOpenPullRequests(FindRepository());
        string folder = Directory.CreateTempSubdirectory("check-open-prs-").FullName;
        int checkedCount = 0;
        int failedCount = 0;
        foreach (JsonElement pullRequest in pullRequests.Where(pullRequest => !IsDraft(pullRequest)))
        {
            int number = pullRequest.GetProperty("number").GetInt32();
            if (IsFromFork(pullRequest))
            {
                Console.WriteLine($"#{number} skipped: from a fork");
                continue;
            }

            checkedCount++;
            if (Check(number, mainCommit, folder) is Problem problem)
            {
                failedCount++;
                Console.WriteLine($"#{number} {problem.Report}");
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
        string url = Run("git", "remote", "get-url", "origin").Trim().TrimEnd('/');
        string[] parts = url.Replace(':', '/').Split('/');
        if (parts.Length < 2)
        {
            throw new InvalidOperationException($"Cannot read the repository from the origin address {url}.");
        }

        string name = parts[^1].EndsWith(".git", StringComparison.Ordinal) ? parts[^1][..^4] : parts[^1];
        return $"{parts[^2]}/{name}";
    }

    private static List<JsonElement> ReadOpenPullRequests(string repository)
    {
        List<JsonElement> all = [];
        int count;
        int page = 1;
        do
        {
            string json = Run("gh", "api", $"repos/{repository}/pulls?state=open&per_page={PageSize}&page={page}");
            using JsonDocument document = JsonDocument.Parse(json);
            List<JsonElement> items = document.RootElement.Clone().EnumerateArray().ToList();
            all.AddRange(items);
            count = items.Count;
            page++;
        }
        while (count == PageSize);

        return all;
    }

    private static bool IsDraft(JsonElement pullRequest) => pullRequest.GetProperty("draft").GetBoolean();

    // A fork's code is a stranger's code: its check must never run here.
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

    private static Problem? Check(int number, string mainCommit, string folder)
    {
        Outcome fetch = Start("git", "fetch", "-q", "origin", $"refs/pull/{number}/head");
        if (fetch.ExitCode != 0)
        {
            return new Problem($"could not be fetched: {FirstLine(fetch.Errors)}");
        }

        string tree = Path.Combine(folder, "tree");
        Run("git", "worktree", "add", "-q", "--detach", tree, "FETCH_HEAD");
        try
        {
            return TakeMain(tree, mainCommit) ?? RunCheck(tree, Path.Combine(folder, $"{number}.log"));
        }
        finally
        {
            Run("git", "worktree", "remove", "--force", tree);
        }
    }

    private static Problem? TakeMain(string tree, string mainCommit)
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
            return null;
        }

        string[] conflicts = Run("git", "-C", tree, "diff", "--name-only", "--diff-filter=U")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return conflicts.Length > 0
            ? new Problem($"conflicts with main: {string.Join(", ", conflicts)}")
            : new Problem($"cannot take main: {FirstLine(merge.Errors)}");
    }

    private static Problem? RunCheck(string tree, string log)
    {
        ProcessStartInfo start = new ProcessStartInfo("sh", ["-c", "exec sh .githooks/check 2>&1"])
        {
            WorkingDirectory = tree,
        };
        Outcome check = Start(start);
        if (check.ExitCode == 0)
        {
            return null;
        }

        File.WriteAllText(log, check.Output);
        IEnumerable<string> lastLines = check.Output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')
            .TakeLast(ShownLines);
        return new Problem($"fails the check with main, all output in {log}:\n{string.Join("\n", lastLines)}");
    }

    private static void DeleteUnlessItHoldsLogs(string folder)
    {
        if (!Directory.EnumerateFiles(folder, "*.log").Any())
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

    private sealed record Problem(string Report);
}
