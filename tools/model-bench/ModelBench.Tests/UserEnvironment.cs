using System.Collections;

namespace ModelBench.Tests;

internal static class UserEnvironment
{
    public static Dictionary<string, string> Read() =>
        Environment
            .GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .ToDictionary(variable => $"{variable.Key}", variable => $"{variable.Value}", StringComparer.Ordinal);
}
