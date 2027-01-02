using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[UnsupportedOSPlatform("windows")]
public sealed class LocalCommandLineTests : IAsyncLifetime
{
    private static string FormatClaude(LaunchMode mode) =>
        $$"""
        #!/bin/bash
        cat > /dev/null
        exec 3<> /dev/tcp/127.0.0.1/11500
        body='{"max_tokens":9,"messages":[{"role":"user","content":"Mend the shelf"}]}'
        printf 'POST /v1/messages HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n' >&3
        printf 'Content-Length: %s\r\n\r\n%s' "${#body}" "$body" >&3
        cat <&3 > /dev/null
        case "$*" in
        *--disable-slash-commands*) echo '{{FormatInit(LaunchMode.WithoutSkills)}}' ;;
        *) echo '{{FormatInit(mode)}}' ;;
        esac
        echo '{"type":"result","terminal_reason":"completed","is_error":false,"result":"Mended."}'
        """;

    private static string FormatInit(LaunchMode mode) => MockLaunch.FormatInit(MockLaunch.ExpectInSandbox(mode));

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _programs = TemporaryFolder.Create("test-programs");

    private readonly StringWriter _output = new StringWriter();

    private readonly MockStartCheck _startCheck = new MockStartCheck();

    private readonly MockSbx _sbx;

    private UsualProxyPort? _port;

    public LocalCommandLineTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock sbx is a shell script.");
        _sbx = new MockSbx();
        _sbx.Allow(network: $"\"localhost:{SandboxNetwork.ModelProxyPort}\"", http: "");
        MockWriterPrompt.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
        MockTemplate.Write(_repository.Files);
        WriteProgram("claude", FormatClaude(LaunchMode.WithoutSkills));
        WriteProgram("dotnet", "#!/bin/sh\n");
    }

    public async ValueTask InitializeAsync() => _port = await UsualProxyPort.TakeAsync();

    public ValueTask DisposeAsync()
    {
        _port?.Dispose();
        _sbx.Dispose();
        _repository.Dispose();
        _programs.Dispose();
        _output.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Assert_a_local_setup_runs_in_the_sandbox_from_the_command_line()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        WriteProgram("claude", FormatClaude(LaunchMode.Handoff));
        MockSessions claude = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await CreateCommandLine(claude, server.Address).RunAsync(
            [$"{MockModelServer.Model}+skills", "--ticket", MockRepository.TicketName, "--repeats", "1"],
            _repository.Files.ProjectFolder);

        Assert.True(exitCode == ExitCode.Done, _output.ToString());
        Assert.Empty(claude.Requests);
        RunResult result = Assert.Single(
            new ResultStore(Path.Combine(_repository.Files.Root, ResultStore.FolderName)).ReadAll());
        Assert.Equal("gpt-oss=20b@nothink+skills", result.Setup);
        Assert.Equal(BuildPlace.Sandbox, result.Place);
        Assert.Equal(1, result.ServerRequests);
        Assert.Equal([new WrapperVersion(Role.Writer, MockTemplate.ClaudeVersion)], result.Versions);
    }

    [Fact]
    public async Task Assert_a_model_that_cannot_be_loaded_stops_before_a_session()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        MockSessions claude = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await CreateCommandLine(claude, server.Address).RunAsync(
            ["unknown:7b+skills", "--ticket", MockRepository.TicketName],
            _repository.Files.ProjectFolder);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains("model 'unknown:7b' not found", _output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(_sbx.Calls, call => call.StartsWith("create", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_the_screen_runs_from_the_command_line()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        WriteProgram("claude", FormatClaude(LaunchMode.Handoff));
        MockSessions claude = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));
        foreach (string ticket in ScreenTickets.Names)
        {
            MockSkills.AddSkilledTicket(_repository, ticket);
        }

        ExitCode exitCode = await CreateCommandLine(claude, server.Address).RunAsync(
            ["--wrappers-skills", "claude", "--models", MockModelServer.Model],
            _repository.Files.ProjectFolder);

        Assert.True(exitCode == ExitCode.Done, _output.ToString());
        Assert.Contains("| claude | gpt-oss:20b@nothink |", _output.ToString(), StringComparison.Ordinal);
        string results = Path.Combine(_repository.Files.Root, ResultStore.FolderName);
        Assert.Equal(2 * ScreenTickets.Names.Count, new ResultStore(results).ReadAll().Count);
        Assert.True(File.Exists(Path.Combine(results, StageReport.FileName)));
    }

    [Fact]
    public async Task Assert_a_screen_that_lacks_a_run_exits_as_stopped()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        MockSessions claude = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));
        WriteProgram("claude", "#!/bin/sh\nexit 1\n");
        foreach (string ticket in ScreenTickets.Names)
        {
            MockSkills.AddSkilledTicket(_repository, ticket);
        }

        ExitCode exitCode = await CreateCommandLine(claude, server.Address).RunAsync(
            ["--wrappers-skills", "claude", "--models", MockModelServer.Model],
            _repository.Files.ProjectFolder);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains("# Screen", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_rehearsal_runs_afresh_with_short_limits_apart_from_the_benchmark()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        MockSessions claude = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));
        _repository.AddTicket("3-1-tool-condition");
        CommandLine command = CreateCommandLine(claude, server.Address);
        string[] arguments = ["--rehearse", MockModelServer.Model];
        await command.RunAsync(arguments, _repository.Files.ProjectFolder);
        int askedByTheFirst = CountModelRequests(server);
        string leftover = LeaveInRehearsal(Wrapper.OpenCode);
        using TemporaryFolder killed = TemporaryFolder.Create("test-killed");
        ResultStore.RecordWorkFolder(Path.GetFullPath(Path.Combine(leftover, "..")), killed.Path);
        SandboxRecords.Add(killed.Path, "modelbench-oak");

        ExitCode exitCode = await command.RunAsync(arguments, _repository.Files.ProjectFolder);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains("passed  claude, without skills", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("failed  opencode, without skills", _output.ToString(), StringComparison.Ordinal);
        Assert.Equal(2 * askedByTheFirst, CountModelRequests(server));
        Assert.False(File.Exists(leftover));
        Assert.Contains("rm modelbench-oak --force", _sbx.Calls);
        Assert.Contains(_sbx.Calls, call => call.Contains("--max-turns 5", StringComparison.Ordinal));
        string results = Path.Combine(_repository.Files.Root, ResultStore.FolderName);
        Assert.Empty(new ResultStore(results).ReadAll());
        RunResult result = Assert.Single(new ResultStore(Path.Combine(results, "rehearsal")).ReadAll());
        Assert.Equal("gpt-oss=20b@nothink", result.Setup);
    }

    [Fact]
    public async Task Assert_a_rehearsal_makes_no_start_check()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        MockSessions claude = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));
        _repository.AddTicket("3-1-tool-condition");

        await CreateCommandLine(claude, server.Address)
            .RunAsync(["--rehearse", MockModelServer.Model], _repository.Files.ProjectFolder);

        Assert.NotEqual(0, CountModelRequests(server));
        Assert.Empty(_startCheck.Requests);
    }

    private string LeaveInRehearsal(Wrapper wrapper)
    {
        ModelChoice model = ModelChoice.Parse(MockModelServer.Model);
        Setup setup = new Setup(model, new NoReviewer(), ReviewMethod.WithoutSkills) { Wrapper = new Named(wrapper) };
        ResultStore store =
            new ResultStore(Path.Combine(_repository.Files.Root, ResultStore.FolderName, "rehearsal"));
        string folder = store.RunFolder("3-1-tool-condition", setup, repeat: 1, BuildPlace.Sandbox);
        Directory.CreateDirectory(folder);
        string leftover = Path.Combine(folder, "leftover.txt");
        File.WriteAllText(leftover, string.Empty);
        return leftover;
    }

    private static int CountModelRequests(MockModelServer server) =>
        server.Requests.Count(request => request.Path == ProxyFixture.Messages);

    private CommandLine CreateCommandLine(MockSessions claude, Uri modelServer)
    {
        Dictionary<string, string> environment = UserEnvironment.Read();
        environment["PATH"] = _programs.Path + Path.PathSeparator + environment["PATH"];
        return new CommandLine(claude, MockSessions.ResolveModelAsync, environment, _output)
        {
            ModelServer = modelServer,
            SandboxProgramName = _sbx.ProgramFile,
            StartCheck = _startCheck,
            Time = new MockTime(DateTimeOffset.UnixEpoch),
        };
    }

    private void WriteProgram(string name, string text)
    {
        string file = Path.Combine(_programs.Path, name);
        File.Delete(file);
        TestFile.Write(file, text);
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    }
}
