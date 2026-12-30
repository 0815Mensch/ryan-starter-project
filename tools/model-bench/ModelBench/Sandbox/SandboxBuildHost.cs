using System.Globalization;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Sandbox;

public sealed class SandboxBuildHost(RepositoryFiles files, ISandbox sandbox, Template template) : IBuildHost
{
    private const string TemporaryFolderInside = "/tmp";

    private const string GitSettingsVariable = "GIT_CONFIG_GLOBAL";

    private const string NoFile = "/dev/null";

    private readonly HashSet<string> _startsThatBuild = new HashSet<string>(StringComparer.Ordinal);

    public BuildPlace Place => BuildPlace.Sandbox;

    public SandboxRules Rules => new SandboxRules(
        TemplateBuildId: template.BuildId,
        NetworkRules: $"deny all by the preset, deny localhost:{SandboxNetwork.ModelProxyPort}");

    public static SandboxBuildHost Create(RepositoryFiles files, SandboxProgram program)
    {
        Template template = Template.Read(Template.LocateManifest(files));
        DockerSandbox sandbox = new DockerSandbox(program, template.Name, [.. InstructionFiles.Names]);
        return new SandboxBuildHost(files, sandbox, template);
    }

    public async Task<BuildRun> RunAsync(string folder, ProcessRequest command)
    {
        Dictionary<string, string> environment = ReplacePathsThatAreNotInside(command.Environment);
        BuildServers.ShareCompiler(environment);
        ProcessRequest inside = command with
        {
            Folder = folder,
            Environment = environment,
        };
        SandboxRun run = await sandbox.RunAsync(
            new SandboxSpec(folder, new None(SandboxNetwork.ModelProxyPort)),
            inside);
        return run switch
        {
            Ran ran => new Grading.Ran(ran.Outcome, ran.Warning),
            Lost lost => new Grading.Lost(lost.Why),
            _ => throw new InvalidOperationException($"Unknown end of a sandbox: {run}"),
        };
    }

    public async Task<ShellWrapper> PrepareRunAsync(
        Ticket ticket,
        Workspace workspace,
        IReadOnlyDictionary<string, string> gitEnvironment)
    {
        if (!_startsThatBuild.Contains(workspace.StartTree))
        {
            await ThrowIfStartDoesNotBuildAsync(ticket);
            _startsThatBuild.Add(workspace.StartTree);
        }

        return ShellWrapper.None;
    }

    private static Dictionary<string, string> ReplacePathsThatAreNotInside(IReadOnlyDictionary<string, string> given)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(given, StringComparer.Ordinal);
        foreach (string name in ClaudeCommand.TemporaryFolderVariables)
        {
            environment[name] = TemporaryFolderInside;
        }

        if (given.TryGetValue(GitSettingsVariable, out string? settingsFile))
        {
            environment[GitSettingsVariable] = NoFile;
            AddGitSettings(environment, settingsFile);
        }

        return environment;
    }

    private static void AddGitSettings(Dictionary<string, string> environment, string settingsFile)
    {
        string[] settings = Git
            .Run(
                AppContext.BaseDirectory,
                new Dictionary<string, string>(),
                "config", "--file", settingsFile, "--list", "-z")
            .Split('\0', StringSplitOptions.RemoveEmptyEntries);
        environment["GIT_CONFIG_COUNT"] = settings.Length.ToString(CultureInfo.InvariantCulture);
        for (int i = 0; i < settings.Length; i++)
        {
            string[] nameAndValue = settings[i].Split('\n', count: 2);
            environment[$"GIT_CONFIG_KEY_{i}"] = nameAndValue[0];
            environment[$"GIT_CONFIG_VALUE_{i}"] = nameAndValue[^1];
        }
    }

    private async Task ThrowIfStartDoesNotBuildAsync(Ticket ticket)
    {
        StartBuild build = await Template.CheckTicketAsync(ticket, files, this);
        if (build is StartFails failed)
        {
            throw new InvalidOperationException(
                $"The unchanged start of {ticket.Name} does not build in the sandbox. "
                + $"{Template.HowToPrepare}\n{failed.Log}");
        }
    }
}
