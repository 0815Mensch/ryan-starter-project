using System.Diagnostics;

namespace ModelBench;

public sealed class Workspace(string repositoryRoot)
{
    public static readonly IReadOnlyList<string> RuleFiles =
    [
        ".editorconfig",
        ".gitattributes",
        ".githooks/check",
        ".gitignore",
        "CodeMetricsConfig.txt",
        "Directory.Build.props",
        "SonarLint.xml",
        "global.json",
    ];

    public void Build(Ticket ticket, string destination, IReadOnlyList<string> skills)
    {
        ThrowIfOutsideTemporaryFolder(destination);
        ThrowIfInsideRepository(destination);
        Folder.Delete(destination);
        Folder.Copy(Path.Combine(repositoryRoot, "tools", "model-bench", "project"), destination);
        CopyRulesAndSkills(destination, skills);
        Git(destination, "init", "--quiet");
        Git(destination, "config", "core.autocrlf", "false");
        if (ticket.StartDiff is { } startDiff)
        {
            Git(destination, "apply", "--whitespace=nowarn", startDiff);
        }

        Commit(destination);
    }

    public static string Git(string folder, params string[] arguments)
    {
        var start = new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        RemoveGitVariables(start);

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("git did not start.");
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0
            ? output
            : throw new InvalidOperationException(
                $"git {string.Join(' ', arguments)} failed: {errors.GetAwaiter().GetResult()}{output}");
    }

    private static void RemoveGitVariables(ProcessStartInfo start)
    {
        var names = start.Environment.Keys
            .Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var name in names)
        {
            start.Environment.Remove(name);
        }
    }

    private static void ThrowIfOutsideTemporaryFolder(string destination)
    {
        var relative = Path.GetRelativePath(Path.GetTempPath(), Path.GetFullPath(destination));
        var isInside = relative != "." && !relative.StartsWith("..", StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
        if (!isInside)
        {
            throw new InvalidOperationException($"{destination} is not inside the temporary folder.");
        }
    }

    private static void ThrowIfInsideRepository(string destination)
    {
        for (var folder = new DirectoryInfo(Path.GetFullPath(destination)); folder is not null; folder = folder.Parent)
        {
            var isAbove = !string.Equals(folder.FullName, Path.GetFullPath(destination), StringComparison.Ordinal);
            if (isAbove && Path.Exists(Path.Combine(folder.FullName, ".git")))
            {
                throw new InvalidOperationException($"{destination} is inside the repository {folder.FullName}.");
            }
        }
    }

    private void CopyRulesAndSkills(string destination, IReadOnlyList<string> skills)
    {
        foreach (var file in RuleFiles)
        {
            Folder.CopyFile(Path.Combine(repositoryRoot, file), Path.Combine(destination, file));
        }

        foreach (var skill in skills)
        {
            var relative = Path.Combine(".claude", "skills", skill);
            Folder.Copy(Path.Combine(repositoryRoot, relative), Path.Combine(destination, relative));
        }
    }

    private static void Commit(string destination)
    {
        Git(destination, "add", "--all", "--force");
        Git(
            destination,
            "-c",
            "user.name=bench",
            "-c",
            "user.email=bench@localhost",
            "-c",
            "commit.gpgsign=false",
            "commit",
            "--quiet",
            "--no-verify",
            "--message",
            "start");
    }
}
