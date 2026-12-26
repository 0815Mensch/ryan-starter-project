using System.Diagnostics;

namespace Starter.Tests;

internal static class ToolScript
{
    public static ProcessStartInfo Prepare(string script, string folder, params string[] arguments)
    {
        string path = Path.Combine(Repository.FindRoot(), "tools", script);
        return new ProcessStartInfo("dotnet", ["run", path, "--", .. arguments]) { WorkingDirectory = folder };
    }
}
