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
    public const string TokenOfTheUser = "token-of-the-user";

    public const string RemountReadOnly = "--remount-ro";

    public static readonly TimeSpan Generous = TimeSpan.FromMinutes(5);

    private const string TrivialProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
        </Project>
        """;

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-bubblewrap");

    public BubblewrapFixture(CopyKind kind = CopyKind.WithoutSkills)
    {
        MockSkills.Write(_repository.Files);
        TestFile.Write(Path.Combine(_repository.Files.ProjectFolder, ".githooks/check"), "exit 0\n");
        TestFile.Write(Path.Combine(_repository.Files.ProjectFolder, "Toolshed.csproj"), TrivialProject);
        Ticket = _repository.ReadTicket();
        Workspace = Workspace.Create(_repository.Files, Ticket, _workFolder, kind);
        Folders = SharedFolders.PrepareSession(Workspace);
        GitEnvironment = Git.CreateBenchEnvironment(_workFolder);
        UserVariables = UserEnvironment.Read();
        PackageFolder = UserVariables.GetValueOrDefault(
            "NUGET_PACKAGES",
            Path.Combine(HomeFolder, ".nuget", "packages"));
        Directory.CreateDirectory(ResultsFolder);
    }

    public Ticket Ticket { get; }

    public Workspace Workspace { get; }

    public SharedFolders Folders { get; }

    public string Copy => Workspace.Root;

    public IReadOnlyDictionary<string, string> GitEnvironment { get; }

    public Dictionary<string, string> UserVariables { get; }

    public string RepositoryFolder => _repository.Files.Root;

    public string ResultsFolder => Path.Combine(RepositoryFolder, ResultStore.FolderName);

    // Windows sets no HOME, and this is read before the test is skipped there.
    public string HomeFolder =>
        UserVariables.GetValueOrDefault("HOME", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public string PackageFolder { get; }

    public IReadOnlyList<string> Words => new BubblewrapCommand(PackageFolder).ListWords(Folders, GitEnvironment);

    public BubblewrapBuildHost CreateHost() => CreateHostThatHides(RepositoryFolder, ResultsFolder, HomeFolder);

    public BubblewrapBuildHost CreateHostThatHides(string repository, string results, string home) =>
        new BubblewrapBuildHost(
            new RepositoryFiles(repository),
            results,
            new Dictionary<string, string>(UserVariables)
            {
                ["HOME"] = home,
                ["NUGET_PACKAGES"] = UserVariables.GetValueOrDefault("NUGET_PACKAGES", PackageFolder),
            });

    public Task<ShellWrapper> PrepareRunAsync(BubblewrapBuildHost host) =>
        host.PrepareRunAsync(Ticket, Workspace, GitEnvironment);

    public BubblewrapCheck CreateCheck() => new BubblewrapCheck([RepositoryFolder, HomeFolder, ResultsFolder]);

    public Task<BuildRun> TryAsync(string script) => TryAsync(script, Generous);

    public Task<BuildRun> TryAsync(string script, TimeSpan limit) =>
        TryAsync(CreateHost(), script, limit);

    public Task<BuildRun> TryAsync(BubblewrapBuildHost host, string script, TimeSpan limit) =>
        host.RunAsync(Copy, CreateRequest("bash", ["-c", script]) with { TimeLimit = limit });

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
        UserShell.RunAsync(Copy, command, UserVariables, input: "");

    public string Wrap(string command) => new ShellWrapper(Words).Wrap(command);

    public string[] InsertBeforeRemounts(params string[] added)
    {
        string[] words = [.. Words];
        int remounts = Array.IndexOf(words, RemountReadOnly);
        return [.. words[..remounts], .. added, .. words[remounts..]];
    }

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
