using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Starter.Tests;

public class WikiTests
{
    private const string BenchResults = "bench-results";

    private const int SomeIgnoredExitCode = 0;

    private const int NoneIgnoredExitCode = 1;

    private static readonly string[] Skipped = [Repository.GitEntry, BenchResults, "bin", "obj", "work"];

    private const string Readme = "README.md";

    private const string Home = "docs/README.md";

    private const string PythonEnvironmentFile = "pyvenv.cfg";

    [Fact]
    public void Assert_the_repo_wiki_is_complete()
    {
        List<string> problems = FindProblems(Repository.FindRoot());

        // Assert.Equal would shorten the list and the names.
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void Assert_a_report_under_bench_results_needs_no_wiki_link()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        string results = Directory.CreateDirectory(Path.Combine(root, BenchResults)).FullName;
        const string report = "report.md";
        File.WriteAllText(Path.Combine(results, report), "[gone](gone.md)");

        List<string> problems = FindProblems(root);
        Directory.Delete(root, recursive: true);

        Assert.DoesNotContain(problems, problem => problem.Contains(report, StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_an_ignored_markdown_file_is_left_out_and_others_are_checked()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        Git(root, "init", "--quiet");
        WriteFile(root, ".gitignore", "bench-report*.md\n");
        WriteFile(root, "tools/local-bridge/bench-report-x.md", "[gone](gone.md)");
        WriteFile(root, "tools/local-bridge/bench-kept.md", "[gone](gone.md)");
        WriteFile(root, "tools/local-bridge/new.md", "[gone](gone.md)");
        Git(root, "add", "-f", "tools/local-bridge/bench-kept.md");

        List<string> problems = FindProblems(root);
        TempFolder.Delete(root);

        Assert.DoesNotContain(problems, problem => problem.Contains("bench-report", StringComparison.Ordinal));
        Assert.Contains(
            problems,
            problem => problem.StartsWith("tools/local-bridge/bench-kept.md: broken link", StringComparison.Ordinal));
        Assert.Contains(
            problems,
            problem => problem.StartsWith("tools/local-bridge/new.md: broken link", StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_the_check_fails_when_git_cannot_answer()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        Directory.CreateDirectory(Path.Combine(root, Repository.GitEntry));
        WriteFile(root, "unlinked.md", "");

        Assert.Throws<InvalidOperationException>(() => FindProblems(root));
        TempFolder.Delete(root);
    }

    [Fact]
    public void Assert_every_kind_of_problem_is_found()
    {
        string tempFolder = Directory.CreateTempSubdirectory().FullName;
        string root = Path.Combine(tempFolder, "work", "repo");
        WriteWikiWithProblems(root);

        List<string> problems = FindProblems(root);
        Directory.Delete(tempFolder, recursive: true);

        Assert.Equal(
            [
                "README.md does not link docs/README.md",
                "docs/README.md does not link docs/wiki/lost.md",
                "docs/wiki/a.md: broken link /A%20b.md",
                "docs/wiki/a.md: broken link gone.md#x",
                "docs/wiki/lost.md does not link docs/README.md",
                "docs/wiki/lost.md is not linked in the wiki",
                "unlinked.md is not linked in the wiki",
            ],
            problems);
    }

    private static void WriteWikiWithProblems(string root)
    {
        Write("README.md", "no link to the wiki");
        Write("docs/README.md", "[a](wiki/a.md) [r](../README.md) [s](../a%20b.md)");
        Write("docs/wiki/a.md", """
            [home](../README.md) [part](/a%20b.md#x) [same](#x) [web](https://example.com/no.md)
            `[code](no.md)` ``[code](no.md)``
            ```
            [code](no.md)
            ```
            [gone](gone.md#x) [case](/A%20b.md)
            """);
        Write("docs/wiki/lost.md", "no way back");
        Write("a b.md", "");
        Write("unlinked.md", "");
        Write("bin/skipped.md", "[gone](gone.md)");
        Write("copy/.git", "another checkout");
        Write("copy/skipped.md", "");
        Write("env/pyvenv.cfg", "home = /usr/bin");
        Write("env/lib/skipped.md", "[gone](gone.md)");

        void Write(string file, string text) => WriteFile(root, file, text);
    }

    private static void Git(string root, params string[] arguments)
    {
        ProgramRun run = ProgramRun.Start(GitStart(root, arguments));
        Assert.True(run.ExitCode == 0, run.Errors);
    }

    private static ProcessStartInfo GitStart(string root, params string[] arguments)
    {
        ProcessStartInfo start = new("git", arguments)
        {
            WorkingDirectory = root,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8,
        };
        start.Environment.Remove("GIT_DIR");
        start.Environment.Remove("GIT_WORK_TREE");
        return start;
    }

    private static void WriteFile(string root, string file, string text)
    {
        string path = Path.Combine(root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static List<string> FindProblems(string root)
    {
        List<string> problems = new List<string>();
        Dictionary<string, HashSet<string>> links = new Dictionary<string, HashSet<string>>();
        foreach (string file in FindCheckedMarkdown(root))
        {
            links[file] = FindTargetsAndAddProblems(root, file, problems);
        }

        problems.AddRange(FindMissingLinks(links));
        problems.Sort(StringComparer.Ordinal);
        return problems;
    }

    private static IEnumerable<string> FindCheckedMarkdown(string root)
    {
        List<string> files = FindMarkdown(root, "").ToList();
        HashSet<string> ignored = FindIgnored(root, files);
        return files.Where(file => !ignored.Contains(file));
    }

    private static HashSet<string> FindIgnored(string root, List<string> files)
    {
        if (files.Count == 0 || !Path.Exists(Path.Combine(root, Repository.GitEntry)))
        {
            return [];
        }

        string input = string.Join('\0', files) + '\0';
        ProgramRun run = ProgramRun.Start(GitStart(root, "check-ignore", "-z", "--stdin"), input);
        if (run.ExitCode is not (SomeIgnoredExitCode or NoneIgnoredExitCode))
        {
            throw new InvalidOperationException($"git check-ignore failed: {run.FirstErrorLine}");
        }

        return run.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
    }

    private static IEnumerable<string> FindMissingLinks(Dictionary<string, HashSet<string>> links)
    {
        List<string> wiki = links.Keys
            .Where(file => file == Home || file.StartsWith("docs/wiki/", StringComparison.Ordinal))
            .ToList();
        List<string> pages = wiki.Where(page => page != Home).ToList();
        IEnumerable<string> unlinked = links.Keys
            .Where(file => file != Home && !wiki.Exists(page => page != file && IsLinked(page, file)))
            .Select(file => $"{file} is not linked in the wiki");
        return pages.Select(page => (From: Home, To: page))
            .Concat(pages.Select(page => (From: page, To: Home)))
            .Prepend((From: Readme, To: Home))
            .Where(link => !IsLinked(link.From, link.To))
            .Select(link => $"{link.From} does not link {link.To}")
            .Concat(unlinked);

        bool IsLinked(string from, string to) =>
            links.TryGetValue(from, out HashSet<string>? targets) && targets.Contains(to);
    }

    private static HashSet<string> FindTargetsAndAddProblems(string root, string file, List<string> problems)
    {
        HashSet<string> targets = new HashSet<string>();
        foreach (string link in FindLinks(File.ReadAllText(Path.Combine(root, file))))
        {
            string path = Uri.UnescapeDataString(link.Split('#')[0]);
            string start = path.StartsWith('/') ? root : Path.Combine(root, file, "..");
            string fullPath = Path.GetFullPath(Path.Combine(start, path.Trim('/')));
            string target = Path.GetRelativePath(root, fullPath).Replace('\\', '/');
            if (ExistsWithThisCase(root, target))
            {
                targets.Add(target);
            }
            else
            {
                problems.Add($"{file}: broken link {link}");
            }
        }

        return targets;
    }

    private static IEnumerable<string> FindMarkdown(string root, string folder)
    {
        string path = Path.Combine(root, folder);
        foreach (string file in Directory.EnumerateFiles(path, "*.md"))
        {
            yield return folder + Path.GetFileName(file);
        }

        foreach (string subfolder in Directory.EnumerateDirectories(path))
        {
            if (Skipped.Contains(Path.GetFileName(subfolder))
                || Path.Exists(Path.Combine(subfolder, Repository.GitEntry))
                || Path.Exists(Path.Combine(subfolder, PythonEnvironmentFile)))
            {
                continue;
            }
            foreach (string file in FindMarkdown(root, $"{folder}{Path.GetFileName(subfolder)}/"))
            {
                yield return file;
            }
        }
    }

    private static IEnumerable<string> FindLinks(string markdown)
    {
        string text = Regex.Replace(
            markdown,
            @"^[ \t]*(`{3,}|~{3,}).*?^[ \t]*\1",
            "",
            RegexOptions.Multiline | RegexOptions.Singleline);
        text = Regex.Replace(text, @"(`+)[^\n]*?\1", "");
        return Regex.Matches(text, @"\]\(([^)\s]+)")
            .Select(match => match.Groups[1].Value)
            .Where(link => !link.StartsWith('#') && !IsWebAddress(link));
    }

    private static bool IsWebAddress(string link) =>
        Regex.IsMatch(link, "^[a-z][a-z0-9+.-]*:", RegexOptions.IgnoreCase);

    // Windows finds a file in any case, GitHub does not.
    private static bool ExistsWithThisCase(string root, string target)
    {
        string folder = root;
        foreach (string name in target.Split('/').Where(name => name != "."))
        {
            if (!Directory.Exists(folder)
                || !Directory.EnumerateFileSystemEntries(folder).Any(entry => Path.GetFileName(entry) == name))
            {
                return false;
            }
            folder = Path.Combine(folder, name);
        }

        return true;
    }
}
