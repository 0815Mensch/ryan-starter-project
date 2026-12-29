using ModelBench.Sessions;

namespace ModelBench.Sandbox;

public sealed class DockerSandbox(
    SandboxProgram program,
    string templateName,
    IReadOnlyList<string> instructionFileNames) : ISandbox
{
    private const int CouldNotRunExitCode = 125;

    private static readonly TimeSpan CreateLimit = TimeSpan.FromMinutes(5);

    private readonly SandboxChecks _checks = new SandboxChecks(program, instructionFileNames);

    // sbx shows C:\Users as /c/Users.
    public static string LocateInside(string path) =>
        path is [char drive, ':', '\\' or '/', ..]
            ? $"/{char.ToLowerInvariant(drive)}{path[2..].Replace('\\', '/')}"
            : path;

    public async Task<SandboxRun> RunAsync(SandboxSpec spec, ProcessRequest command)
    {
        if (await program.IsDaemonStoppedAsync())
        {
            return new Lost(SandboxProgram.HowToStartDaemon);
        }

        string name = $"modelbench-{Guid.NewGuid():N}";
        SandboxRun run;
        ProcessOutcome removal;
        try
        {
            run = await RunInNewAsync(name, spec, command);
        }
        finally
        {
            removal = await program.RemoveSandboxAsync(name);
        }

        return run is Lost || removal is Finished { ExitCode: 0 }
            ? run
            : new Lost($"The sandbox {name} could not be removed: {Describe(removal)}");
    }

    private static string[] ListCreateArguments(string name, string templateName, SandboxSpec spec) =>
    [
        "create", "shell", spec.SharedFolder,
        "--name", name,
        "--template", templateName,
        "--pull", "never",
        "--skills", "off",
        "--static-mcp", "none",
        .. spec.Network is None none ? ["--deny-network", $"localhost:{none.DeniedPort}"] : Array.Empty<string>(),
    ];

    private static string[] ListExecArguments(string name, ProcessRequest command) =>
    [
        "exec", "-i",
        "-w", LocateInside(command.Folder),
        .. command.Environment.SelectMany(variable => new[] { "-e", $"{variable.Key}={variable.Value}" }),
        name,
        command.FileName,
        .. command.Arguments,
    ];

    private static string Describe(ProcessOutcome outcome) =>
        outcome is TimedOut ? "sbx did not answer in time." : (outcome.Output + outcome.Errors).Trim();

    private async Task<SandboxRun> RunInNewAsync(string name, SandboxSpec spec, ProcessRequest command)
    {
        ProcessOutcome creation = await program.RunAsync(ListCreateArguments(name, templateName, spec), CreateLimit);
        if (creation is not Finished { ExitCode: 0 })
        {
            return new Lost($"The sandbox could not be made: {Describe(creation)}");
        }

        string opening = await _checks.FindOpeningAsync(name, spec);
        if (opening.Length > 0)
        {
            return new Lost(opening);
        }

        ProcessOutcome start = await ReadStartAsync(name);
        if (start is not Finished { ExitCode: 0, Output.Length: > 0 })
        {
            return new Lost($"The sandbox does not say when it started: {Describe(start)}");
        }

        ProcessOutcome outcome = await program.RunAsync(
            ListExecArguments(name, command),
            command.TimeLimit,
            command.Input);
        return await IsLostAsync(name, start, outcome)
            ? new Lost($"The sandbox was lost during {command.FileName}: {Describe(outcome)}")
            : new Ran(outcome);
    }

    private async Task<bool> IsLostAsync(string name, ProcessOutcome start, ProcessOutcome outcome)
    {
        if (outcome is NotStarted or Finished { ExitCode: CouldNotRunExitCode })
        {
            return true;
        }

        // A sandbox that is only too busy to answer is still there: the work in it is at fault, not the sandbox.
        ProcessOutcome startAfterwards = await ReadStartAsync(name);
        return startAfterwards is not TimedOut && startAfterwards.Output != start.Output;
    }

    // sbx may start a stopped sandbox again, so that it answers. The system in it then has another id.
    private Task<ProcessOutcome> ReadStartAsync(string name) =>
        program.RunAsync(["exec", name, "cat", "/proc/sys/kernel/random/boot_id"]);
}

public sealed class SandboxProgram(string fileName, IReadOnlyDictionary<string, string> userEnvironment)
{
    public const string UsualName = "sbx";

    public const string HowToStartDaemon = "sbx is not running. Start it with: sbx daemon start --detach";

    public static readonly TimeSpan AnswerLimit = TimeSpan.FromMinutes(2);

    // A daemon that a call of the runner starts would end with that call, and every sandbox with it.
    public async Task<bool> IsDaemonStoppedAsync()
    {
        ProcessOutcome status = await RunAsync(["daemon", "status"]);
        return status.Output.Contains("stopped", StringComparison.OrdinalIgnoreCase);
    }

    public Task<ProcessOutcome> RunAsync(IReadOnlyList<string> arguments) => RunAsync(arguments, AnswerLimit);

    public Task<ProcessOutcome> RunAsync(IReadOnlyList<string> arguments, TimeSpan limit, string input = "") =>
        ProcessRunner.RunAsync(new ProcessRequest(
            FileName: fileName,
            Arguments: arguments,
            // sbx may hand keys it finds in its variables to a sandbox.
            Environment: PassedVariables.Select(userEnvironment).ToDictionary(StringComparer.Ordinal),
            Folder: AppContext.BaseDirectory,
            Input: input,
            TimeLimit: limit));

    public Task<ProcessOutcome> RemoveSandboxAsync(string name) => RunAsync(["rm", name, "--force"]);
}
