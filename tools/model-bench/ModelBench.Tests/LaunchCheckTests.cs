using System.Text;
using System.Text.Json;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class LaunchCheckTests : IDisposable
{
    private const string BashIntro = "Executes a bash command and returns its output.";

    private const string BashRest = "- `cd` carries to the next call only in the main session.";

    private const string GitBashSyntaxParagraph =
        "This tool runs Git Bash (POSIX sh), not cmd.exe or PowerShell. "
        + "Use Unix shell syntax: `/dev/null` not `NUL`, forward slashes, `$VAR` not `%VAR%` or `$env:VAR`.";

    private const string GitBashPathParagraph =
        "Git Bash converts `/tmp/...` and `/c/...` paths for Windows programs such as python and node "
        + "only in arguments and environment variables, not inside a script, a heredoc or inline code, "
        + "even where `$HOME` or `$(pwd)` put them there. "
        + "Inside code, use a relative path or a drive path such as `C:/...`, or pass the path as an argument. "
        + "`/tmp` is usually not `C:/tmp`. "
        + "Do not give `/tmp/...` paths to Read or Write, which look for them on the current drive.";

    private static readonly string LinuxBash = string.Join("\n\n", BashIntro, BashRest);

    private static readonly string WindowsBash =
        string.Join("\n\n", BashIntro, GitBashSyntaxParagraph, GitBashPathParagraph, BashRest);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    public void Dispose() => _repository.Dispose();

    [Fact]
    public async Task Assert_the_launch_check_replaces_paths_dates_platform_and_version_lines()
    {
        string cloud = await CheckAsync(new Machine(Platform: "linux", Shell: "bash", Date: "2026-12-30"));
        string cloudText = await ReadAsync(LaunchCheck.SystemFile);
        string computer = await CheckAsync(
            new Machine(Platform: "win32", Shell: "PowerShell", Date: "2027-01-02") { Version = "2.1.359.1ab" });

        Assert.Equal(cloud, computer);
        Assert.Equal(
            """
            x-anthropic-billing-header: cc_version=<version>; cc_entrypoint=sdk-cli;

            You are an agent.

            # Environment
             - Primary working directory: <folder>/copy
             - Platform: <platform>
             - Shell: <platform>
             - OS Version: <platform>
            Today's date is <date>.
            """.ReplaceLineEndings("\n"),
            cloudText);
        Assert.Contains("\"name\": \"Bash\"", await ReadAsync(LaunchCheck.ToolsFile), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_another_text_or_tool_gives_another_hash()
    {
        Machine machine = new Machine(Platform: "linux", Shell: "bash", Date: "2026-12-30");

        LaunchHashes usual = await CheckHashesAsync(machine);
        LaunchHashes otherText = await CheckHashesAsync(machine with { Identity = "You are a carpenter." });
        LaunchHashes otherTool = await CheckHashesAsync(machine with { Tool = "PowerShell" });

        Assert.NotEqual(usual.System, otherText.System);
        Assert.Equal(usual.Tools, otherText.Tools);
        Assert.Equal(usual.System, otherTool.System);
        Assert.NotEqual(usual.Tools, otherTool.Tools);
    }

    [Fact]
    public async Task Assert_the_windows_bash_note_gives_the_same_hashes_as_linux()
    {
        Machine linux = new Machine(Platform: "linux", Shell: "bash", Date: "2026-12-30");
        LaunchHashes usual = await CheckHashesAsync(linux);
        string usualTools = await ReadAsync(LaunchCheck.ToolsFile);

        Machine windowsMachine = linux with { Platform = "win32", Shell = "PowerShell", Description = WindowsBash };
        LaunchHashes windows = await CheckHashesAsync(windowsMachine);
        string windowsTools = await ReadAsync(LaunchCheck.ToolsFile);

        Assert.Equal(usual, windows);
        Assert.Equal(usualTools, windowsTools);
        Assert.DoesNotContain("Git Bash", windowsTools, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_changed_windows_note_gives_another_tools_hash()
    {
        Machine linux = new Machine(Platform: "linux", Shell: "bash", Date: "2026-12-30");
        LaunchHashes usual = await CheckHashesAsync(linux);

        string changedBash = WindowsBash.Replace("Git Bash converts", "Git Bash changes", StringComparison.Ordinal);
        LaunchHashes changed = await CheckHashesAsync(linux with { Description = changedBash });

        Assert.NotEqual(usual.Tools, changed.Tools);
        Assert.Contains("Git Bash changes", await ReadAsync(LaunchCheck.ToolsFile), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_windows_note_in_another_tool_is_kept()
    {
        Machine powerShell = new Machine(Platform: "win32", Shell: "PowerShell", Date: "2026-12-30")
        {
            Tool = "PowerShell",
            Description = WindowsBash,
        };
        LaunchHashes withNote = await CheckHashesAsync(powerShell);
        string withNoteTools = await ReadAsync(LaunchCheck.ToolsFile);
        LaunchHashes withoutNote = await CheckHashesAsync(powerShell with { Description = LinuxBash });

        Assert.NotEqual(withoutNote.Tools, withNote.Tools);
        Assert.Contains(GitBashSyntaxParagraph, withNoteTools, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_launch_without_a_request_stops_with_the_reason()
    {
        using StringWriter output = new StringWriter();
        MockSessions sessions = new MockSessions(_ => MockSessions.Finish(output: "", errors: "No such model."));

        ExitCode exitCode = await RunAsync(sessions, output);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains("sent no request. No such model.", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_launch_with_a_differing_list_stops()
    {
        LaunchSurface judging = MockLaunch.Expect(LaunchMode.Judging);
        using StringWriter output = new StringWriter();
        MockSessions sessions = new MockSessions(_ => MockSessions.Finish(MockLaunch.FormatInit(judging)));

        ExitCode exitCode = await RunAsync(sessions, output);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains("tools -Bash", output.ToString(), StringComparison.Ordinal);
    }

    private async Task<LaunchHashes> CheckHashesAsync(Machine machine)
    {
        string output = await CheckAsync(machine);
        return new LaunchHashes(
            System: HashAfter(output, "System text:"),
            Tools: HashAfter(output, "Tools:"));
    }

    private static string HashAfter(string output, string label) => output
        .Split('\n')
        .First(line => line.StartsWith(label, StringComparison.Ordinal))
        .Split(':')[1]
        .Trim();

    private async Task<string> CheckAsync(Machine machine)
    {
        using StringWriter output = new StringWriter();
        MockSessions sessions = new MockSessions(request =>
        {
            Send(machine, request);
            return MockSessions.ReadFixture("session.jsonl");
        });

        ExitCode exitCode = await RunAsync(sessions, output);

        Assert.True(exitCode == ExitCode.Done, output.ToString());
        return output.ToString().ReplaceLineEndings("\n");
    }

    private Task<ExitCode> RunAsync(MockSessions sessions, StringWriter output) =>
        new CommandLine(sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), output)
            .RunAsync([LaunchCheck.Option], _repository.Files.Root);

    private Task<string> ReadAsync(string file) => File.ReadAllTextAsync(
        Path.Combine(ResultsFolder, file),
        TestContext.Current.CancellationToken);

    private static void Send(Machine machine, SessionRequest request)
    {
        using HttpClient client = new HttpClient();
        using HttpRequestMessage message = new HttpRequestMessage(
            HttpMethod.Post,
            $"{request.ExtraEnvironment["ANTHROPIC_BASE_URL"]}/v1/messages?beta=true")
        {
            Content = new StringContent(Body(machine, request), Encoding.UTF8, "application/json"),
        };
        using HttpResponseMessage answer = client.Send(message, TestContext.Current.CancellationToken);
    }

    private static string Body(Machine machine, SessionRequest request)
    {
        string billing = $"x-anthropic-billing-header: cc_version={machine.Version}; cc_entrypoint=sdk-cli;";
        string environment = EnvironmentText(machine, request);
        return JsonSerializer.Serialize(new
        {
            system = new[]
            {
                new { type = "text", text = billing },
                new { type = "text", text = machine.Identity },
            },
            messages = new[]
            {
                new { role = "user", content = new[] { new { type = "text", text = request.Prompt } } },
                new { role = "system", content = new[] { new { type = "text", text = environment } } },
            },
            tools = new[] { new { name = machine.Tool, description = machine.Description } },
        });
    }

    private static string EnvironmentText(Machine machine, SessionRequest request) => $"""
        # Environment
         - Primary working directory: {request.Folder}
         - Platform: {machine.Platform}
         - Shell: {machine.Shell}
         - OS Version: {machine.Platform} 1.0
        Today's date is {machine.Date}.
        """;

    private sealed record LaunchHashes(string System, string Tools);

    private sealed record Machine(string Platform, string Shell, string Date)
    {
        public string Identity { get; init; } = "You are an agent.";

        public string Version { get; init; } = "2.1.358.32e";

        public string Tool { get; init; } = "Bash";

        public string Description { get; init; } = LinuxBash;
    }
}
