using System.Diagnostics;

namespace ModelBench.Tests.Mocks;

public static class MockPipe
{
    public static void AddPipeThatGitRefuses(string folder)
    {
        using Process mkfifo = Process.Start("mkfifo", Path.Combine(folder, "pipe"));
        mkfifo.WaitForExit();
    }
}
