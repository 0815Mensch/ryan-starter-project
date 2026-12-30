using ModelBench.Copies;

namespace ModelBench.Guard;

public static class StartScripts
{
    public const string HooksFolder = ".githooks";

    public const string CheckFile = HooksFolder + "/check";

    public const string WaitJobFile = "tools/wait-job/WaitJob.cs";

    private const string ToolsFolder = "tools";

    private static readonly Dictionary<string, string> TrustedGitOnly =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_NO_REPLACE_OBJECTS"] = "1",
        };

    public static ShellDecision JudgeCheck(ShellScope scope, string folder) =>
        IsUnchanged(CheckFile, scope, folder)
            ? new Allowed()
            : new Refused($"{CheckFile} was changed since the start, so it may not run and nothing may be pushed.");

    public static ShellDecision JudgeTools(ShellScope scope, string folder) =>
        IsUnchanged(ToolsFolder, scope, folder)
            ? new Allowed()
            : new Refused($"{ToolsFolder}/ was changed since the start, so none of its scripts may run.");

    private static bool IsUnchanged(string path, ShellScope scope, string folder)
    {
        string[] files = ListFiles(Path.Combine(folder, path));
        string[] names = [.. files.Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))];
        string[] hashes = SplitLines(Git.RunWithInput(
            scope.Copy,
            TrustedGitOnly,
            input: string.Concat(files.Select(file => file + "\n")),
            "hash-object",
            "--no-filters",
            "--stdin-paths"));
        IEnumerable<string> now = hashes.Zip(names, (hash, name) => $"{hash} {name}");
        string[] atStart = SplitLines(Git.Run(
            scope.Copy,
            TrustedGitOnly,
            "ls-tree",
            "-r",
            "--full-tree",
            "--format=%(objectname) %(path)",
            scope.StartTree,
            "--",
            path));
        return atStart.Length > 0 && atStart.ToHashSet(StringComparer.Ordinal).SetEquals(now);
    }

    private static string[] ListFiles(string path) =>
        Directory.Exists(path)
            ? Directory.GetFiles(path, "*", SearchOption.AllDirectories)
            : [.. new[] { path }.Where(File.Exists)];

    private static string[] SplitLines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
