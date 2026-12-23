using System.Text.RegularExpressions;

namespace Starter.Tests;

public class WikiTests
{
    private static readonly string[] Skipped = [".git", "bin", "obj", "work"];

    private const string Home = "docs/README.md";

    [Fact]
    public void TheRepoWikiIsComplete()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Path.Exists(Path.Combine(root.FullName, ".git")))
            root = root.Parent!;

        var problems = Problems(root.FullName);

        // Assert.Equal would shorten the list and the names.
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void FindsEveryKindOfProblem()
    {
        var temp = Directory.CreateTempSubdirectory().FullName;
        var root = Path.Combine(temp, "work", "repo");
        void Write(string file, string text)
        {
            var path = Path.Combine(root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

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

        var problems = Problems(root);
        Directory.Delete(temp, true);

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

    private static List<string> Problems(string root)
    {
        var problems = new List<string>();
        var links = new Dictionary<string, HashSet<string>>();
        foreach (var file in Markdown(root, ""))
        {
            var targets = links[file] = [];
            foreach (var link in Links(File.ReadAllText(Path.Combine(root, file))))
            {
                var path = Uri.UnescapeDataString(link.Split('#')[0]);
                var from = path.StartsWith('/') ? root : Path.GetDirectoryName(Path.Combine(root, file))!;
                var target = Path.GetRelativePath(root, Path.GetFullPath(Path.Combine(from, path.Trim('/')))).Replace('\\', '/');
                if (ExistsWithThisCase(root, target))
                    targets.Add(target);
                else
                    problems.Add($"{file}: broken link {link}");
            }
        }

        bool Linked(string from, string to) => links.TryGetValue(from, out var targets) && targets.Contains(to);
        var wiki = links.Keys.Where(f => f == Home || f.StartsWith("docs/wiki/", StringComparison.Ordinal)).ToList();
        if (!Linked("README.md", Home))
            problems.Add($"README.md does not link {Home}");
        foreach (var page in wiki.Where(p => p != Home))
        {
            if (!Linked(Home, page))
                problems.Add($"{Home} does not link {page}");
            if (!Linked(page, Home))
                problems.Add($"{page} does not link {Home}");
        }

        problems.AddRange(links.Keys
            .Where(file => file != Home && !wiki.Any(page => page != file && Linked(page, file)))
            .Select(file => $"{file} is not linked in the wiki"));
        problems.Sort(StringComparer.Ordinal);
        return problems;
    }

    private static IEnumerable<string> Markdown(string root, string folder)
    {
        var path = Path.Combine(root, folder);
        foreach (var file in Directory.EnumerateFiles(path, "*.md"))
            yield return folder + Path.GetFileName(file);

        foreach (var sub in Directory.EnumerateDirectories(path))
        {
            if (Skipped.Contains(Path.GetFileName(sub)) || Path.Exists(Path.Combine(sub, ".git")))
                continue;
            foreach (var file in Markdown(root, $"{folder}{Path.GetFileName(sub)}/"))
                yield return file;
        }
    }

    private static IEnumerable<string> Links(string markdown)
    {
        var text = Regex.Replace(markdown, @"^[ \t]*(`{3,}|~{3,}).*?^[ \t]*\1", "", RegexOptions.Multiline | RegexOptions.Singleline);
        text = Regex.Replace(text, @"(`+)[^\n]*?\1", "");
        return Regex.Matches(text, @"\]\(([^)\s]+)")
            .Select(match => match.Groups[1].Value)
            .Where(link => !link.StartsWith('#') && !Regex.IsMatch(link, "^[a-z][a-z0-9+.-]*:", RegexOptions.IgnoreCase));
    }

    // Windows finds a file in any case, GitHub does not.
    private static bool ExistsWithThisCase(string root, string target)
    {
        var folder = root;
        foreach (var name in target.Split('/').Where(name => name != "."))
        {
            if (!Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any(entry => Path.GetFileName(entry) == name))
                return false;
            folder = Path.Combine(folder, name);
        }

        return true;
    }
}
