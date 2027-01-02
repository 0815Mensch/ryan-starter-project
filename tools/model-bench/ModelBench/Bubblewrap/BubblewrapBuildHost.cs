using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Bubblewrap;

public sealed class BubblewrapBuildHost(
    RepositoryFiles files,
    string resultsFolder,
    IReadOnlyDictionary<string, string> userEnvironment) : IBuildHost
{
    private const string HowToFillPackages =
        "Fill the NuGet folder with: dotnet restore tools/model-bench/project/Toolshed.slnx";

    private static readonly TimeSpan StartBuildLimit = TimeSpan.FromMinutes(10);

    private readonly BubblewrapCommand _command = new BubblewrapCommand(LocatePackages(userEnvironment));

    private readonly BubblewrapCheck _check =
        new BubblewrapCheck([files.Root, resultsFolder, .. ListHomes(userEnvironment)]);

    private readonly HashSet<string> _ticketsWhoseStartBuilds = new HashSet<string>(StringComparer.Ordinal);

    public BuildPlace Place => BuildPlace.Bubblewrap;

    public async Task<BuildRun> RunAsync(string folder, ProcessRequest command)
    {
        SharedFolders folders = SharedFolders.OfBuild(folder);
        IReadOnlyList<string> words = _command.ListWords(folders, command.Environment);
        string opening = await FindOpeningAsync(words, folders);
        return opening.Length > 0
            ? new Lost(opening)
            : new Ran(await BubblewrapCommand.RunAsync(words, command));
    }

    public async Task<ShellWrapper> PrepareRunAsync(
        Ticket ticket,
        Workspace workspace,
        IReadOnlyDictionary<string, string> gitEnvironment)
    {
        SharedFolders folders = SharedFolders.PrepareSession(workspace);
        IReadOnlyList<string> words = _command.ListWords(folders, gitEnvironment);
        string opening = await FindOpeningAsync(words, folders);
        if (opening.Length > 0)
        {
            throw new InvalidOperationException(opening);
        }

        if (!_ticketsWhoseStartBuilds.Contains(ticket.Name))
        {
            await BuildStartAsync(ticket);
            _ticketsWhoseStartBuilds.Add(ticket.Name);
        }

        return new ShellWrapper(words) { KeepsWorkFolder = workspace.HasSkills };
    }

    private static string LocatePackages(IReadOnlyDictionary<string, string> environment)
    {
        string named = environment.GetValueOrDefault("NUGET_PACKAGES", "");
        return Path.GetFullPath(
            named.Length > 0 ? named : Path.Combine(LocateHome(environment), ".nuget", "packages"));
    }

    private static string LocateHome(IReadOnlyDictionary<string, string> environment)
    {
        string named = environment.GetValueOrDefault("HOME", "");
        return named.Length > 0 ? named : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    // An unknown home is an empty path, which the check would read as the folder of the copy.
    private static IEnumerable<string> ListHomes(IReadOnlyDictionary<string, string> environment) =>
        new[] { LocateHome(environment) }.Where(home => home.Length > 0);

    private async Task<string> FindOpeningAsync(IReadOnlyList<string> words, SharedFolders folders) =>
        Directory.Exists(_command.PackageFolder)
            ? await _check.FindOpeningAsync(words, folders)
            : $"There are no NuGet packages in {_command.PackageFolder}. {HowToFillPackages}";

    private async Task BuildStartAsync(Ticket ticket)
    {
        using TemporaryFolder startFolder = TemporaryFolder.Create("start-build");
        Workspace start = Workspace.Create(files, ticket, startFolder);
        BuildRun run = await RunAsync(
            start.Root,
            new ProcessRequest(
                FileName: "dotnet",
                Arguments: ["build"],
                Environment: Git.CreateBenchEnvironment(startFolder),
                Folder: start.Root,
                Input: "",
                TimeLimit: StartBuildLimit));
        if (run is not Ran { Outcome: Finished { ExitCode: 0 } })
        {
            throw new InvalidOperationException(
                $"The unchanged start of {ticket.Name} does not build in bubblewrap. {HowToFillPackages}\n"
                + DescribeFailure(run));
        }
    }

    private static string DescribeFailure(BuildRun run) => run switch
    {
        Ran { Outcome: TimedOut } => $"It took longer than {StartBuildLimit.TotalMinutes} minutes.",
        Ran ran => ran.Outcome.Output + ran.Outcome.Errors,
        Lost lost => lost.Why,
        _ => "",
    };
}
