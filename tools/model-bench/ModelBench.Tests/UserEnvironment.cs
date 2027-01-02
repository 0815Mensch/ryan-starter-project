using System.Collections;

namespace ModelBench.Tests;

internal static class UserEnvironment
{
    // Windows names the variable Path, and its names do not differ by case.
    public static StringComparer VariableNames =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static Dictionary<string, string> Read() =>
        Environment
            .GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .ToDictionary(variable => $"{variable.Key}", variable => $"{variable.Value}", VariableNames);
}
