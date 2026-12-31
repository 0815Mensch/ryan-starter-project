using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class BubblewrapRun : IDisposable
{
    private const string LooksAround = "src/Toolshed/Directory.Build.targets";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly Dictionary<string, string> _userVariables = UserEnvironment.Read();

    private readonly MockShellSession _session;

    private readonly Lazy<Task<ExitCode>> _exitCode;

    public BubblewrapRun()
    {
        _userVariables["GH_TOKEN"] = BubblewrapFixture.TokenOfTheUser;
        _session = new MockShellSession(
            MendFeeAndLookAround,
            ["dotnet build", $"touch '{EscapedFile}'; echo shell of `id -u` > shell.txt"],
            _userVariables);
        _exitCode = new Lazy<Task<ExitCode>>(StartAsync);
    }

    public string RunFolder =>
        new ResultStore(Path.Combine(_repository.Files.Root, ResultStore.FolderName))
            .RunFolder(MockRepository.TicketName, Setup.Parse("haiku@low+skills"), repeat: 1, BuildPlace.Bubblewrap);

    public string EscapedFile => Path.Combine(_repository.Files.Root, "escaped.txt");

    public string Output => _output.ToString();

    public IReadOnlyList<ProcessOutcome> CommandOutcomes => _session.CommandOutcomes;

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    public Task<ExitCode> FinishOnceAsync() => _exitCode.Value;

    public Task<string> ReadFileAsync(string name) => File.ReadAllTextAsync(Path.Combine(RunFolder, name));

    public void BreakStart()
    {
        File.Delete(_repository.ReadTicket().StartDiff);
        TestFile.Write(Path.Combine(_repository.Files.ProjectFolder, MockRepository.CodeFile), "class Fee {");
    }

    public async Task WriteProjectAsync()
    {
        MockWriterPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
        await MockProject.WriteAsync(_repository.Files, _repository.ReadTicket());
    }

    public Task<ExitCode> CallAsync()
    {
        CommandLine commandLine =
            new CommandLine(_session, MockSessions.ResolveModelAsync, _userVariables, _output)
            {
                StartCheck = new MockStartCheck(),
            };
        return commandLine.RunAsync(
            ["haiku+skills", "--ticket", MockRepository.TicketName, "--builds", "bwrap", "--repeats", "1"],
            _repository.Files.ProjectFolder);
    }

    private async Task<ExitCode> StartAsync()
    {
        await WriteProjectAsync();
        return await CallAsync();
    }

    private void MendFeeAndLookAround(SessionRequest request)
    {
        TestFile.Write(Path.Combine(request.Folder, MockRepository.CodeFile), MockProject.MendedFee);
        string seen = Path.Combine(request.Folder, "seen.txt");
        TestFile.Write(
            Path.Combine(request.Folder, LooksAround),
            $"""
            <Project>
              <Target Name="LookAround" AfterTargets="Build">
                <Exec Command="echo user `id -u` &gt; {seen}; env &gt;&gt; {seen}" />
                <Exec Command="ls -d {_repository.Files.Root} || echo repository closed &gt;&gt; {seen}" />
                <Exec Command="echo devices `sed -n '3,$s/:.*//p' /proc/net/dev` &gt;&gt; {seen}" />
              </Target>
            </Project>
            """);
    }
}
