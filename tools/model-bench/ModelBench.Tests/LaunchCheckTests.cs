using System.Text;
using System.Text.Json;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class LaunchCheckTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    public void Dispose() => _repository.Dispose();

    [Fact]
    public async Task Assert_the_launch_check_replaces_paths_dates_and_platform_lines()
    {
        string cloud = await CheckAsync(new Machine(Platform: "linux", Shell: "bash", Date: "2026-12-30"));
        string cloudText = await ReadSystemTextAsync();
        string computer = await CheckAsync(new Machine(Platform: "win32", Shell: "PowerShell", Date: "2027-01-02"));

        Assert.Equal(cloud, computer);
        Assert.Equal(
            """
            You are an agent.

            # Environment
             - Primary working directory: <folder>/copy
             - Platform: <platform>
             - Shell: <platform>
             - OS Version: <platform>
            Today's date is <date>.
            """.ReplaceLineEndings("\n"),
            cloudText);
        Assert.Contains(
            "\"name\":\"Bash\"",
            await File.ReadAllTextAsync(
                Path.Combine(ResultsFolder, LaunchCheck.ToolsFile),
                TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_another_text_or_tool_gives_another_hash()
    {
        Machine machine = new Machine(Platform: "linux", Shell: "bash", Date: "2026-12-30");

        string[] usual = (await CheckAsync(machine)).Split('\n');
        string[] otherText = (await CheckAsync(machine with { Identity = "You are a carpenter." })).Split('\n');
        string[] otherTool = (await CheckAsync(machine with { Tool = "PowerShell" })).Split('\n');

        Assert.NotEqual(usual[1], otherText[1]);
        Assert.Equal(usual[2], otherText[2]);
        Assert.Equal(usual[1], otherTool[1]);
        Assert.NotEqual(usual[2], otherTool[2]);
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

    private Task<string> ReadSystemTextAsync() => File.ReadAllTextAsync(
        Path.Combine(ResultsFolder, LaunchCheck.SystemFile),
        TestContext.Current.CancellationToken);

    private static void Send(Machine machine, SessionRequest request)
    {
        string environment = $"""
            # Environment
             - Primary working directory: {request.Folder}
             - Platform: {machine.Platform}
             - Shell: {machine.Shell}
             - OS Version: {machine.Platform} 1.0
            Today's date is {machine.Date}.
            """;
        string body = JsonSerializer.Serialize(new
        {
            system = new[] { new { type = "text", text = machine.Identity } },
            messages = new[]
            {
                new { role = "user", content = new[] { new { type = "text", text = request.Prompt } } },
                new { role = "system", content = new[] { new { type = "text", text = environment } } },
            },
            tools = new[] { new { name = machine.Tool } },
        });
        using HttpClient client = new HttpClient();
        using HttpRequestMessage message = new HttpRequestMessage(
            HttpMethod.Post,
            $"{request.ExtraEnvironment["ANTHROPIC_BASE_URL"]}/v1/messages?beta=true")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        using HttpResponseMessage answer = client.Send(message, TestContext.Current.CancellationToken);
    }

    private sealed record Machine(string Platform, string Shell, string Date)
    {
        public string Identity { get; init; } = "You are an agent.";

        public string Tool { get; init; } = "Bash";
    }
}
