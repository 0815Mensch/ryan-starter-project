using ModelBench.Sessions;

namespace ModelBench.Sandbox;

public interface ISandbox
{
    Task<SandboxRun> RunAsync(SandboxSpec spec, ProcessRequest command);
}

public sealed record SandboxSpec(string SharedFolder, SandboxNetwork Network);

public abstract record SandboxNetwork
{
    public const int ModelProxyPort = 11500;

    private protected SandboxNetwork()
    {
    }
}

public sealed record ProxyOnly(int Port) : SandboxNetwork;

public sealed record None(int DeniedPort) : SandboxNetwork;

public abstract record SandboxRun
{
    private protected SandboxRun()
    {
    }
}

public sealed record Ran(ProcessOutcome Outcome, string Warning = "") : SandboxRun;

public sealed record Lost(string Why) : SandboxRun;
