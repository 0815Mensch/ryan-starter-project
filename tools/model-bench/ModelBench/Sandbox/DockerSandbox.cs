using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Sandbox;

public sealed class DockerSandbox(
    SandboxProgram program,
    string templateName,
    IReadOnlyList<string> instructionFileNames) : ISandbox
{
    private const int CouldNotRunExitCode = 125;

    private readonly SandboxChecks _checks = new SandboxChecks(program, instructionFileNames);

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
        ProcessOutcome creation = await program.RunAsync(
            ListCreateArguments(name, templateName, spec),
            program.CreateLimit);
        Task<SandboxRun> running = RunInNewAsync(name, creation, spec, command);
        await Task.WhenAny(running);
        ProcessOutcome removal = await UpToTwiceAsync(() => program.RemoveSandboxAsync(name), IsRemoved);
        bool wasNeverMade = creation is NotStarted or Finished { ExitCode: not 0 };
        if (!wasNeverMade && !IsRemoved(removal))
        {
            string folder = TemporaryFolder.LocateOwnerOf(spec.SharedFolder);
            string why = DescribeLeft(name, folder, removal) + await DescribeEndAsync(running);
            TemporaryFolder.Leave(folder, why);
            throw new SandboxLeftException(why, running.Exception);
        }

        return await running;
    }

    private static string DescribeLeft(string name, string folder, ProcessOutcome removal) =>
        $"The sandbox {name} could not be removed: {Describe(removal)}\n"
        + $"It can still change {folder}, which the runner left as it is. "
        + $"Remove the sandbox by hand first, with sbx rm {name} --force, then that folder.";

    private static async Task<string> DescribeEndAsync(Task<SandboxRun> ended)
    {
        if (ended.Exception is AggregateException failure)
        {
            return $"\nBefore that the run failed: {failure.InnerException?.Message}";
        }

        return await ended is Lost lost ? $"\nBefore that the run was lost: {lost.Why}" : "";
    }

    private static async Task<ProcessOutcome> UpToTwiceAsync(
        Func<Task<ProcessOutcome>> attempt,
        Func<ProcessOutcome, bool> isDone)
    {
        ProcessOutcome first = await attempt();
        return isDone(first) ? first : await attempt();
    }

    private static bool IsRemoved(ProcessOutcome removal) => removal is Finished { ExitCode: 0 };

    private static bool IsStartRead(ProcessOutcome read) => read is Finished { ExitCode: 0, Output.Length: > 0 };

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

    private static string Describe(ProcessOutcome outcome)
    {
        if (outcome is TimedOut)
        {
            return "sbx did not answer in time.";
        }

        string text = (outcome.Output + outcome.Errors).Trim();
        return text.Length == 0 ? "sbx printed nothing." : text;
    }

    private async Task<SandboxRun> RunInNewAsync(
        string name,
        ProcessOutcome creation,
        SandboxSpec spec,
        ProcessRequest command)
    {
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
        if (!IsStartRead(start))
        {
            return new Lost($"The sandbox does not say when it started: {Describe(start)}");
        }

        ProcessOutcome outcome = await program.RunCommandAsync(ListExecArguments(name, command), command);
        return await EndOfCommandAsync(name, command, start, outcome);
    }

    private async Task<SandboxRun> EndOfCommandAsync(
        string name,
        ProcessRequest command,
        ProcessOutcome start,
        ProcessOutcome outcome)
    {
        if (outcome is NotStarted or Finished { ExitCode: CouldNotRunExitCode })
        {
            return new Lost($"The sandbox was lost during {command.FileName}: {Describe(outcome)}");
        }

        ProcessOutcome startAfterwards = await UpToTwiceAsync(() => ReadStartAsync(name), IsStartRead);
        if (!IsStartRead(startAfterwards))
        {
            return new Ran(
                outcome,
                $"The sandbox did not say whether it started again, so its run is kept: {Describe(startAfterwards)}");
        }

        return startAfterwards.Output == start.Output
            ? new Ran(outcome)
            : new Lost($"The sandbox was lost during {command.FileName}: {Describe(outcome)}");
    }

    private Task<ProcessOutcome> ReadStartAsync(string name) =>
        program.RunAsync(["exec", name, "cat", "/proc/sys/kernel/random/boot_id"]);
}

public sealed class SandboxProgram(string fileName, IReadOnlyDictionary<string, string> userEnvironment)
{
    public const string UsualName = "sbx";

    public const string HowToStartDaemon = "sbx is not running. Start it with: sbx daemon start --detach";

    public TimeSpan AnswerLimit { get; init; } = TimeSpan.FromMinutes(2);

    public DiskSpace Disk { get; init; } = DiskSpace.OfTemporaryFolder;

    public TimeSpan CreateLimit { get; init; } = TimeSpan.FromMinutes(5);

    public async Task<bool> IsDaemonStoppedAsync()
    {
        ProcessOutcome status = await RunAsync(["daemon", "status"]);
        return status.Output.Contains("stopped", StringComparison.OrdinalIgnoreCase);
    }

    public Task<ProcessOutcome> RunAsync(IReadOnlyList<string> arguments) => RunAsync(arguments, AnswerLimit);

    public Task<ProcessOutcome> RunAsync(IReadOnlyList<string> arguments, TimeSpan limit, string input = "") =>
        ProcessRunner.RunAsync(CreateRequest(arguments, limit, input));

    public Task<ProcessOutcome> RunCommandAsync(IReadOnlyList<string> arguments, ProcessRequest command) =>
        ProcessRunner.RunAsync(
            CreateRequest(arguments, command.TimeLimit, command.Input) with { IsLastLine = command.IsLastLine });

    public Task<ProcessOutcome> RemoveSandboxAsync(string name) => RunAsync(["rm", name, "--force"]);

    private ProcessRequest CreateRequest(IReadOnlyList<string> arguments, TimeSpan limit, string input) =>
        new ProcessRequest(
            FileName: fileName,
            Arguments: arguments,
            Environment: PassedVariables.Select(userEnvironment).ToDictionary(StringComparer.Ordinal),
            Folder: AppContext.BaseDirectory,
            Input: input,
            TimeLimit: limit)
        {
            Disk = Disk,
        };
}
