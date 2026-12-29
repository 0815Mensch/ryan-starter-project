using System.Diagnostics;

namespace ModelBench.Sessions;

public static class ProgramTree
{
    private static readonly TimeSpan TimeForStopping = TimeSpan.FromSeconds(5);

    public static IProgramTree Create() => OperatingSystem.IsWindows()
        ? new WindowsProgramTree(TimeForStopping)
        : new LinuxProgramTree(LinuxProgramTree.Kill, TimeForStopping);
}

public interface IProgramTree : IDisposable
{
    void Start(Process process);

    Task StopAllAsync();
}
