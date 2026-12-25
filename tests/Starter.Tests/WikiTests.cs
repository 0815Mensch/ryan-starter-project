using System.Text.RegularExpressions;

namespace Starter.Tests;

public class WikiTests
{
    private static readonly string[] Skipped = [GitEntry, "bin", "obj", "work"];

    private const string GitEntry = ".git";

    private const string Readme = "README.md";

    private const string Home = "docs/README.md";

    [Fact]
    public void Assert_the_repo_wiki_is_complete()
    {
        var problems = FindProblems(FindRepoRoot());

        // Assert.Equal would shorten the list and the names.
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void Assert_every_kind_of_problem_is_found()
    {
        var temp = Directory.CreateTempSubdirectory().FullName;
        var root = Path.Combine(temp, "work", "repo");
        WriteWikiWithProblems(root);

        var problems = FindProblems(root);
        Directory.Delete(temp, recursive: true);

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

    private static string FindRepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Path.Exists(Path.Combine(folder.FullName, GitEntry)))
        {
            folder = folder.Parent
                ?? throw new InvalidOperationException("The tests do not run inside the repository.");
        }

        return folder.FullName;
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

        void Write(string file, string text)
        {
            var path = Path.Combine(root, file);
            Directory.CreateDirectory(Path.Combine(path, ".."));
            File.WriteAllText(path, text);
        }
    }

    private static List<string> FindProblems(string root)
    {
        var problems = new List<string>();
        var links = new Dictionary<string, HashSet<string>>();
        foreach (var file in FindMarkdown(root, ""))
        {
            links[file] = FindTargetsAndAddProblems(root, file, problems);
        }

        problems.AddRange(FindMissingLinks(links));
        problems.Sort(StringComparer.Ordinal);
        return problems;
    }

    private static IEnumerable<string> FindMissingLinks(Dictionary<string, HashSet<string>> links)
    {
        var wiki = links.Keys
            .Where(file => file == Home || file.StartsWith("docs/wiki/", StringComparison.Ordinal))
            .ToList();
        var pages = wiki.Where(page => page != Home).ToList();
        var unlinked = links.Keys
            .Where(file => file != Home && !wiki.Exists(page => page != file && IsLinked(page, file)))
            .Select(file => $"{file} is not linked in the wiki");
        return pages.Select(page => (From: Home, To: page))
            .Concat(pages.Select(page => (From: page, To: Home)))
            .Prepend((From: Readme, To: Home))
            .Where(link => !IsLinked(link.From, link.To))
            .Select(link => $"{link.From} does not link {link.To}")
            .Concat(unlinked);

        bool IsLinked(string from, string to) => links.TryGetValue(from, out var targets) && targets.Contains(to);
    }

    private static HashSet<string> FindTargetsAndAddProblems(string root, string file, List<string> problems)
    {
        var targets = new HashSet<string>();
        foreach (var link in FindLinks(File.ReadAllText(Path.Combine(root, file))))
        {
            var path = Uri.UnescapeDataString(link.Split('#')[0]);
            var start = path.StartsWith('/') ? root : Path.Combine(root, file, "..");
            var fullPath = Path.GetFullPath(Path.Combine(start, path.Trim('/')));
            var target = Path.GetRelativePath(root, fullPath).Replace('\\', '/');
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
        var path = Path.Combine(root, folder);
        foreach (var file in Directory.EnumerateFiles(path, "*.md"))
        {
            yield return folder + Path.GetFileName(file);
        }

        foreach (var sub in Directory.EnumerateDirectories(path))
        {
            if (Skipped.Contains(Path.GetFileName(sub)) || Path.Exists(Path.Combine(sub, GitEntry)))
            {
                continue;
            }
            foreach (var file in FindMarkdown(root, $"{folder}{Path.GetFileName(sub)}/"))
            {
                yield return file;
            }
        }
    }

    private static IEnumerable<string> FindLinks(string markdown)
    {
        var text = Regex.Replace(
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
        var folder = root;
        foreach (var name in target.Split('/').Where(name => name != "."))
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
