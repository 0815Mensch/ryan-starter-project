using System.Diagnostics;
using System.Text;

namespace ModelBench.Copies;

public static class Git
{
    public static string Run(
        string folder,
        IReadOnlyDictionary<string, string> environment,
        params string[] arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = folder,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        SetEnvironment(start, environment);
        ProgramRun run = ProgramRun.Start(start);
        return run.ExitCode == 0
            ? run.Output
            : throw new InvalidOperationException($"git {arguments[0]} failed in {folder}: {run.Errors.Trim()}");
    }

    public static IReadOnlyDictionary<string, string> BenchEnvironment(TemporaryFolder work)
    {
        string emptyFile = Path.Combine(work.Path, "git-empty");
        File.WriteAllText(emptyFile, "");
        string settingsFile = Path.Combine(work.Path, "git-settings");
        File.WriteAllText(settingsFile, WriteSettings(emptyFile));
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_CONFIG_GLOBAL"] = settingsFile,
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_ATTR_NOSYSTEM"] = "1",
        };
    }

    // An inherited GIT_DIR or GIT_INDEX_FILE would make git write somewhere else.
    private static void SetEnvironment(ProcessStartInfo start, IReadOnlyDictionary<string, string> environment)
    {
        string[] inherited = [.. start.Environment.Keys];
        foreach (string name in inherited.Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)))
        {
            start.Environment.Remove(name);
        }

        foreach (KeyValuePair<string, string> variable in environment)
        {
            start.Environment[variable.Key] = variable.Value;
        }
    }

    // The two files replace the user's own ignore and attribute files in the home folder.
    private static string WriteSettings(string emptyFile)
    {
        string quoted = $"\"{emptyFile.Replace('\\', '/')}\"";
        string[] lines =
        [
            "[user]",
            "name = bench",
            "email = bench@example.invalid",
            "[commit]",
            "gpgSign = false",
            "[core]",
            "autocrlf = input",
            $"excludesFile = {quoted}",
            $"attributesFile = {quoted}",
            "[init]",
            "defaultBranch = main",
        ];
        return string.Join('\n', lines) + "\n";
    }
}
