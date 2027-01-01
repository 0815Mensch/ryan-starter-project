using System.Text.RegularExpressions;

namespace ModelBench.Machines;

public static partial class OllamaSettings
{
    private const string Prefix = "OLLAMA_";

    private static readonly string[] SecretParts = ["KEY", "TOKEN", "SECRET", "PASSWORD", "AUTH"];

    public static IReadOnlyList<string> Unknown { get; } = [MachineFacts.UnknownText];

    public static IReadOnlyList<string> Format(IEnumerable<KeyValuePair<string, string>> variables) =>
    [
        .. variables
            .Where(variable => variable.Key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(variable => variable.Key, StringComparer.Ordinal)
            .Select(variable => $"{variable.Key}={Hide(variable.Key, variable.Value)}"),
    ];

    private static string Hide(string name, string value)
    {
        bool isSecret = Array.Exists(SecretParts, part => name.Contains(part, StringComparison.OrdinalIgnoreCase));
        return isSecret ? "set" : UserInAddress().Replace(value, "***@");
    }

    // The user and password before "@": after "//", or a "name:password" that starts an entry.
    [GeneratedRegex(@"(?<=//)[^/,\s]*@|(?<=^|[,\s])[^/,\s]*:[^/,\s]*@", RegexOptions.ExplicitCapture)]
    private static partial Regex UserInAddress();
}
