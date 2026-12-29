using System.Text.Json;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

internal static class GuardScope
{
    public static ShellScope Read(SessionRequest request)
    {
        string file = Path.Combine(request.SettingsFile, "..", GuardHook.ScopeFileName);
        ShellScope? scope = JsonSerializer.Deserialize<ShellScope>(File.ReadAllText(file));
        Assert.NotNull(scope);
        return scope;
    }
}
