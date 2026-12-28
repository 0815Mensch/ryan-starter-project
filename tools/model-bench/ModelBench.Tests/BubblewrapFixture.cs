using ModelBench.Bubblewrap;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

internal sealed class BubblewrapFixture : IDisposable
{
    public static readonly TimeSpan Generous = TimeSpan.FromMinutes(5);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-bubblewrap");

    public BubblewrapFixture()
    {
        Workspace = Workspace.Create(_repository.Files, _repository.ReadTicket(), _workFolder);
        GitEnvironment = Git.CreateBenchEnvironment(_workFolder);
        UserVariables = UserEnvironment.Read();
        Directory.CreateDirectory(ResultsFolder);
    }

    public Workspace Workspace { get; }

    public string Copy => Workspace.Root;

    public IReadOnlyDictionary<string, string> GitEnvironment { get; }

    public Dictionary<string, string> UserVariables { get; }

    public string RepositoryFolder => _repository.Files.Root;

    public string ResultsFolder => Path.Combine(RepositoryFolder, ResultStore.FolderName);

    public string HomeFolder => UserVariables["HOME"];

    public string PackageFolder =>
        UserVariables.GetValueOrDefault("NUGET_PACKAGES", Path.Combine(HomeFolder, ".nuget", "packages"));

    public IReadOnlyList<string> Words => new BubblewrapCommand(PackageFolder).ListWords(Copy, GitEnvironment);

    public BubblewrapBuildHost CreateHost() =>
        new BubblewrapBuildHost(_repository.Files, ResultsFolder, UserVariables);

    public BubblewrapCheck CreateCheck() => new BubblewrapCheck([RepositoryFolder, HomeFolder, ResultsFolder]);

    public Task<BuildRun> TryAsync(string script) => TryAsync(script, Generous);

    public Task<BuildRun> TryAsync(string script, TimeSpan limit) =>
        CreateHost().RunAsync(Copy, CreateRequest("bash", ["-c", script]) with { TimeLimit = limit });

    public Task<ProcessOutcome> StartAsync(string script) =>
        BubblewrapCommand.RunAsync(Words, CreateRequest("bash", ["-c", script]));

    public async Task<ProcessOutcome> RunAsync(string script) =>
        Assert.IsType<Ran>(await TryAsync(script)).Outcome;

    public async Task<string> ReadAsync(string script)
    {
        Finished finished = Assert.IsType<Finished>(await RunAsync(script));
        Assert.True(finished.ExitCode == 0, $"{finished.ExitCode}: {finished.Output}{finished.Errors}");
        return finished.Output;
    }

    public Task<ProcessOutcome> RunInShellOfTheUserAsync(string command) =>
        ProcessRunner.RunAsync(CreateRequest("bash", ["-c", command]) with { Environment = UserVariables });

    public string Wrap(string command) => new ShellWrapper(Words).Wrap(command);

    public void Dispose()
    {
        _repository.Dispose();
        _workFolder.Dispose();
    }

    private ProcessRequest CreateRequest(string program, IReadOnlyList<string> arguments) =>
        new ProcessRequest(
            FileName: program,
            Arguments: arguments,
            Environment: GitEnvironment,
            Folder: Copy,
            Input: "",
            TimeLimit: Generous);
}
