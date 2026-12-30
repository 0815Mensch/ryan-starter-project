using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Grading;

public interface IBuildHost
{
    BuildPlace Place { get; }

    Task<ShellWrapper> PrepareRunAsync(
        Ticket ticket,
        Workspace workspace,
        IReadOnlyDictionary<string, string> gitEnvironment);

    Task<BuildRun> RunAsync(string folder, ProcessRequest command);
}

public abstract record BuildRun
{
    private protected BuildRun()
    {
    }
}

public sealed record Ran(ProcessOutcome Outcome, string Warning = "") : BuildRun;

public sealed record Lost(string Why) : BuildRun;
