using System.Text.RegularExpressions;

namespace ModelBench.Machines;

internal sealed partial class LinuxOllamaSettings(string root, ReadProgram readProgram)
{
    private static readonly string[] ServiceQuery =
        ["show", "ollama", "-p", "LoadState", "-p", "Environment", "-p", "EnvironmentFiles"];

    public async Task<IReadOnlyList<string>> ReadAsync()
    {
        foreach (string process in SystemFile.ListFolders(Path.Combine(root, "proc")).Where(IsServer))
        {
            if (SystemFile.TryRead(Path.Combine(process, "environ"), out string environment))
            {
                return Format(environment.Split('\0'));
            }
        }

        return await ReadServiceAsync();
    }

    private static bool IsServer(string process) =>
        SystemFile.Read(Path.Combine(process, "cmdline")).Split('\0') is [string program, "serve", ..]
        && Path.GetFileName(program) == "ollama";

    private async Task<IReadOnlyList<string>> ReadServiceAsync()
    {
        string[] lines = (await readProgram("systemctl", ServiceQuery)).Split('\n', StringSplitOptions.TrimEntries);
        // The variables of an environment file are not in "Environment", so the list would be incomplete.
        if (!lines.Contains("LoadState=loaded", StringComparer.Ordinal)
            || Array.Exists(lines, line => line.StartsWith("EnvironmentFiles=", StringComparison.Ordinal)))
        {
            return OllamaSettings.Unknown;
        }

        const string prefix = "Environment=";
        string line = Array.Find(lines, line => line.StartsWith(prefix, StringComparison.Ordinal)) ?? prefix;
        return Format(QuotedOrPlain().Matches(line[prefix.Length..]).Select(match => Unquote(match.Value)));
    }

    private static string Unquote(string entry) =>
        entry.StartsWith('"') ? Escaped().Replace(entry[1..^1], "${kept}") : entry;

    private static IReadOnlyList<string> Format(IEnumerable<string> entries) => OllamaSettings.Format(
        entries
            .Select(entry => entry.Split('=', 2))
            .Where(parts => parts.Length == 2)
            .Select(parts => KeyValuePair.Create(parts[0], parts[1])));

    [GeneratedRegex("\"(\\\\.|[^\"\\\\])*\"|\\S+", RegexOptions.ExplicitCapture)]
    private static partial Regex QuotedOrPlain();

    [GeneratedRegex(@"\\(?<kept>.)", RegexOptions.ExplicitCapture)]
    private static partial Regex Escaped();
}
