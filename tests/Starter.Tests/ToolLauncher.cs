using System.Diagnostics;

namespace Starter.Tests;

internal static class ToolLauncher
{
    private const string PipeTypedLine = "echo typed | \"$@\"";

    public static ProcessStartInfo PrepareStart(string toolFile, string workingFolder, params string[] arguments)
    {
        string toolPath = Path.Combine(Repository.FindRoot(), "tools", toolFile);
        return new ProcessStartInfo("dotnet", ["run", toolPath, "--", .. arguments])
        {
            WorkingDirectory = workingFolder,
        };
    }

    public static ProcessStartInfo PrepareStartWithTypedInput(
        string toolFile,
        string workingFolder,
        params string[] arguments)
    {
        ProcessStartInfo toolStart = PrepareStart(toolFile: toolFile, workingFolder: workingFolder, arguments);
        return new ProcessStartInfo("sh", ["-c", PipeTypedLine, "sh", toolStart.FileName, .. toolStart.ArgumentList])
        {
            WorkingDirectory = workingFolder,
        };
    }
}
