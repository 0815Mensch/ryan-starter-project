using System.Diagnostics;
using System.Text;

namespace ModelBench.Copies;

public static class Git
{
    private const string VariablePrefix = "GIT_";

    private const string SwitchedOn = "1";

    public static string Run(
        string folder,
        IReadOnlyDictionary<string, string> environment,
        params string[] arguments) =>
        RunWithInput(folder, environment, input: "", arguments);

    public static string RunWithInput(
        string folder,
        IReadOnlyDictionary<string, string> environment,
        string input,
        params string[] arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = folder,
            StandardInputEncoding = new UTF8Encoding(),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        SetEnvironment(start, environment);
        ProgramRun run = ProgramRun.Start(start, input);
        return run.ExitCode == 0
            ? run.Output
            : throw new InvalidOperationException($"git {arguments[0]} failed in {folder}: {run.Errors.Trim()}");
    }

    public static IReadOnlyDictionary<string, string> CreateBenchEnvironment(TemporaryFolder work)
    {
        string emptyFile = WriteFile(work, name: "git-empty", text: "");
        string settingsFile = WriteFile(work, name: "git-settings", text: FormatSettings(emptyFile));
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_CONFIG_GLOBAL"] = settingsFile,
            ["GIT_CONFIG_NOSYSTEM"] = SwitchedOn,
            ["GIT_ATTR_NOSYSTEM"] = SwitchedOn,
        };
    }

    private static void SetEnvironment(ProcessStartInfo start, IReadOnlyDictionary<string, string> environment)
    {
        string[] inherited = [.. start.Environment.Keys];
        foreach (string name in inherited.Where(IsGitVariable))
        {
            start.Environment.Remove(name);
        }

        foreach (KeyValuePair<string, string> variable in environment)
        {
            start.Environment[variable.Key] = variable.Value;
        }
    }

    private static bool IsGitVariable(string name) =>
        name.StartsWith(VariablePrefix, StringComparison.OrdinalIgnoreCase);

    private static string WriteFile(TemporaryFolder folder, string name, string text)
    {
        string path = Path.Combine(folder.Path, name);
        File.WriteAllText(path, text);
        return path;
    }

    private static string FormatSettings(string emptyFile)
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
