using System.Collections.Concurrent;
using System.Diagnostics;

namespace Starter.Tests;

internal static class ToolLauncher
{
    private const string PipeTypedLine = "echo typed | \"$@\"";

    private static readonly ConcurrentDictionary<string, Lazy<ProgramRun>> Builds =
        new ConcurrentDictionary<string, Lazy<ProgramRun>>();

    public static ProcessStartInfo PrepareStart(string toolFile, string workingFolder, params string[] arguments)
    {
        string toolPath = Path.Combine(Repository.FindRoot(), "tools", toolFile);
        AssertBuilt(toolPath);
        return new ProcessStartInfo("dotnet", ["run", "--no-build", toolPath, "--", .. arguments])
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

    // Tests that run side by side must not build one tool at the same time.
    private static void AssertBuilt(string toolPath)
    {
        ProgramRun build = Builds.GetOrAdd(
            toolPath,
            path => new Lazy<ProgramRun>(() => ProgramRun.Start(new ProcessStartInfo("dotnet", ["build", path]))))
            .Value;
        Assert.True(build.ExitCode == 0, build.Output);
    }
}
