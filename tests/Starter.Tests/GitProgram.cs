using System.Diagnostics;
using System.Text;

namespace Starter.Tests;

internal static class GitProgram
{
    public static ProgramRun Run(string folder, string input, params string[] arguments)
    {
        ProcessStartInfo start = new("git", arguments)
        {
            WorkingDirectory = folder,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8,
        };
        start.Environment.Remove("GIT_DIR");
        start.Environment.Remove("GIT_WORK_TREE");
        return ProgramRun.Start(start, input);
    }

    public static void Succeed(string folder, params string[] arguments)
    {
        ProgramRun run = Run(folder, "", arguments);
        Assert.True(run.ExitCode == 0, run.Errors);
    }
}
