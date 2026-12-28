using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Grading;

public interface IBuildHost
{
    BuildPlace Place { get; }

    Task<BuildRun> RunAsync(string folder, ProcessRequest command);
}

public abstract record BuildRun
{
    private protected BuildRun()
    {
    }
}

public sealed record Ran(ProcessOutcome Outcome) : BuildRun;

public sealed record Lost(string Why) : BuildRun;
