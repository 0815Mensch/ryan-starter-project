using System.Diagnostics;

namespace Starter.Tests;

internal static class GitCommand
{
    public static string RunGit(string folder, params string[] arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo(
            "git",
            ["-c", "user.name=Cook", "-c", "user.email=cook@localhost", "-c", "commit.gpgsign=false", .. arguments])
        { WorkingDirectory = folder };
        ProgramRun run = ProgramRun.Start(start);
        Assert.True(run.ExitCode == 0, run.Errors);
        return run.Output;
    }
}
