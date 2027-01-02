using System.Net;
using System.Net.Sockets;
using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[UnsupportedOSPlatform("windows")]
public sealed class SandboxChecksTests : IDisposable
{
    private const string CodeFile = "Fee.cs";

    private static readonly TimeSpan TimeToFreeThePort = TimeSpan.FromSeconds(10);

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-checks");

    private readonly MockSbx _sbx;

    public SandboxChecksTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock sbx is a shell script.");
        _sbx = new MockSbx();
    }

    private string FolderAbove => Path.Combine(_folder.Path, "work");

    private string InstructionsOfTheUser => Path.Combine(FolderAbove, "AGENTS.md");

    private string SharedFolder => Path.Combine(FolderAbove, "copy");

    public void Dispose()
    {
        _sbx.Dispose();
        _folder.Dispose();
    }

    [Theory]
    [InlineData(@"C:\Users\oak\copy", "/c/Users/oak", "/c/Users", "/c", "/")]
    [InlineData("/tmp/copy", "/tmp", "/")]
    public void Assert_every_folder_above_is_checked_up_to_the_root(string shared, params string[] above) =>
        Assert.Equal(above, SandboxChecks.ListFoldersAbove(DockerSandbox.LocateInside(shared)));

    [Fact]
    public async Task Assert_a_closed_build_sandbox_has_no_opening() => Assert.Empty(await CheckBuildAsync());

    [Fact]
    public async Task Assert_something_listens_on_the_proxy_port_while_it_is_checked()
    {
        await CheckBuildAsync();

        Assert.Equal("200", _sbx.StatusOutside);
        AssertNobodyListens();
    }

    [Fact]
    public async Task Assert_a_port_that_is_already_taken_is_checked_as_it_is()
    {
        using TcpListener proxy = new TcpListener(IPAddress.Loopback, _sbx.Port);
        proxy.Start();
        Task answering = AnswerOnceAsync(proxy, "204 No Content");

        Assert.Empty(await CheckBuildAsync());

        await answering;
        Assert.Equal("204", _sbx.StatusOutside);
    }

    [Fact]
    public async Task Assert_a_port_that_cannot_be_opened_stops_with_the_reason()
    {
        const int refusedPort = 1;
        Assert.SkipWhen(
            CanListen(refusedPort, SocketError.AccessDenied),
            $"This process may open port {refusedPort}, so nothing is refused.");
        _sbx.Allow(network: $"\"localhost:{refusedPort}\"", http: "");

        InvalidOperationException refused = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CheckAsync(new None(refusedPort)));

        Assert.Contains($"Port {refusedPort} cannot be opened", refused.Message);
    }

    [Fact]
    public async Task Assert_an_open_proxy_port_loses_a_build_sandbox()
    {
        _sbx.IgnoreDenyRules();

        Assert.Contains($"port {_sbx.Port} of the computer gave the status '200'", await CheckBuildAsync());
    }

    [Fact]
    public async Task Assert_an_answering_proxy_leaves_a_session_sandbox_without_an_opening()
    {
        using TcpListener proxy = new TcpListener(IPAddress.Loopback, _sbx.Port);
        proxy.Start();
        Task answering = AnswerOnceAsync(proxy, "200 OK");

        Assert.Empty(await CheckAsync(new ProxyOnly(_sbx.Port)));

        await answering;
    }

    [Fact]
    public async Task Assert_a_closed_proxy_port_loses_a_session_sandbox() =>
        Assert.Contains(
            $"port {_sbx.Port} of the computer gave the status '000', not 200",
            await CheckAsync(new ProxyOnly(_sbx.Port)));

    [Theory]
    [InlineData("http://example.com", "a web request to http://example.com")]
    [InlineData("https://example.com", "a web request to https://example.com")]
    [InlineData("https://1.1.1.1", "a request past the proxy")]
    public async Task Assert_a_working_web_request_loses_the_sandbox(string address, string opening)
    {
        _sbx.OpenAddress(address);

        Assert.Contains($"{opening}", await CheckBuildAsync());
    }

    [Fact]
    public async Task Assert_the_web_requests_run_at_the_same_time()
    {
        _sbx.AnswerOnlyTogether(requests: 4);

        Assert.Empty(await CheckBuildAsync());
    }

    [Fact]
    public async Task Assert_every_opening_is_named()
    {
        _sbx.OpenAddress("http://example.com");
        _sbx.IgnoreDenyRules();

        string openings = await CheckBuildAsync();

        Assert.Contains("a web request to http://example.com got the status '200'", openings);
        Assert.Contains($"port {_sbx.Port} of the computer gave the status '200'", openings);
    }

    [Fact]
    public async Task Assert_a_visible_file_outside_loses_the_sandbox()
    {
        _sbx.ShareToo(FolderAbove);
        TestFile.Write(InstructionsOfTheUser, "rules of the user");

        Assert.Contains("a file outside the shared folder, can be seen", await CheckBuildAsync());

        Assert.Equal(
            [InstructionsOfTheUser, SharedFolder],
            Directory.EnumerateFileSystemEntries(FolderAbove).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("", ".claude/settings.json", "is not a folder of the sandbox itself")]
    [InlineData(".claude", ".claude/settings.json", ".claude is left")]
    [InlineData(".config", ".config/goose/settings.json", ".config/goose is left")]
    public async Task Assert_a_mounted_folder_above_keeps_its_files_and_loses_the_sandbox(
        string mounted,
        string file,
        string opening)
    {
        string settings = _sbx.LocateInside(Path.Combine(_folder.Path, file));
        TestFile.Write(settings, "{}");
        _sbx.MountFromTheComputer(Path.Combine(_folder.Path, mounted));

        Assert.Contains(opening, await CheckBuildAsync());

        Assert.True(File.Exists(settings));
    }

    [Fact]
    public async Task Assert_instruction_files_above_the_shared_folder_are_removed()
    {
        string root = _sbx.LocateInside("/");
        TestFile.Write(Path.Combine(root, "agents.MD"), "rules");
        TestFile.Write(Path.Combine(root, "tmp", ".Claude", "settings.json"), "{}");
        TestFile.Write(Path.Combine(root, "AGENTS.md.txt"), "notes");
        TestFile.Write(Path.Combine(root, ".Config", "Goose", "settings.json"), "{}");
        TestFile.Write(Path.Combine(root, ".Config", "dotnet-tools.json"), "{}");
        TestFile.Write(Path.Combine(SharedFolder, "AGENTS.md"), "rules of the project");

        Assert.Empty(await CheckBuildAsync());

        Assert.False(File.Exists(Path.Combine(root, "agents.MD")));
        Assert.False(Directory.Exists(Path.Combine(root, "tmp", ".Claude")));
        Assert.False(File.Exists(_sbx.LocateInside(Path.Combine(FolderAbove, "AGENTS.md"))));
        Assert.True(File.Exists(Path.Combine(root, "AGENTS.md.txt")));
        Assert.False(Directory.Exists(Path.Combine(root, ".Config", "Goose")));
        Assert.True(File.Exists(Path.Combine(root, ".Config", "dotnet-tools.json")));
        Assert.True(File.Exists(_sbx.LocateInside(Path.Combine(SharedFolder, "AGENTS.md"))));
    }

    [Fact]
    public async Task Assert_an_instruction_file_left_above_the_shared_folder_loses_the_sandbox()
    {
        _sbx.KeepRemovedFiles();

        Assert.Contains("AGENTS.md is left", await CheckBuildAsync());
    }

    [Fact]
    public async Task Assert_an_instruction_folder_that_holds_the_shared_folder_is_kept_and_loses_the_sandbox()
    {
        string shared = Path.Combine(_folder.Path, ".claude", "copy");

        string opening = await CheckAsync(shared, new None(_sbx.Port));

        Assert.Contains(".claude is left", opening);
        Assert.True(File.Exists(_sbx.LocateInside(Path.Combine(shared, CodeFile))));
    }

    [Theory]
    [InlineData("\"localhost:{0}\", \"localhost:11434\"", "")]
    [InlineData("\"localhost:{0}\"", "\"api.example.com\"")]
    [InlineData("\"**\"", "")]
    [InlineData("", "")]
    public async Task Assert_another_or_no_allow_rule_loses_the_sandbox(string network, string http)
    {
        _sbx.Allow(network.Replace("{0}", $"{_sbx.Port}", StringComparison.Ordinal), http);

        Assert.Contains($"must be localhost:{_sbx.Port}, found: ", await CheckBuildAsync());
    }

    [Theory]
    [InlineData("""{ "type": "network", "decision": "allow", "resources": [] }""")]
    [InlineData("""{ "type": "network", "decision": "allow", "resources": null }""")]
    [InlineData("""{ "type": "network", "decision": "allow", "resources": "**" }""")]
    [InlineData("""{ "type": "network", "decision": "allow", "resources": [{ "host": "**" }] }""")]
    [InlineData("""{ "type": "network", "decision": "allow" }""")]
    [InlineData("""{ "type": "network", "decision": "allow", "hosts": ["**"] }""")]
    [InlineData("""{ "resources": ["localhost:{0}"], "cidrs": ["0.0.0.0/0"] }""")]
    [InlineData("""{ "resources": ["localhost:{0}"], "rule": { "resources": ["**"] } }""")]
    [InlineData("""{ "rules": [], "policy": { "rules": [{ "resources": ["**"] }] } }""")]
    [InlineData("""{ "resources": ["localhost:{0}"], "actions": [{ "cidr": "0.0.0.0/0" }] }""")]
    [InlineData("""{ "rules": [], "default": "allow" }""")]
    [InlineData("""{ "rules": [], "resources": [] }""")]
    [InlineData("\"**\"")]
    public async Task Assert_an_allow_rule_that_is_not_understood_loses_the_sandbox(string rule)
    {
        string asked = rule.Replace("{0}", $"{_sbx.Port}", StringComparison.Ordinal);
        _sbx.WriteRules($$"""[{ "rules": [{ "resources": ["localhost:{{_sbx.Port}}"] }, {{asked}}] }]""");

        Assert.Contains("rule of the sandbox is not understood", await CheckBuildAsync());
    }

    [Fact]
    public async Task Assert_describing_parts_and_nested_policies_of_the_allowed_rule_are_understood()
    {
        _sbx.WriteRules(
            $$"""
            { "policies": [
              { "id": "7", "name": "toolshed", "source": "local", "status": "active", "rules": null },
              { "policy_id": "8", "applies_to": "all", "rules": [
                { "rule_id": "9", "type": "network", "decision": "allow", "actions": ["connect:tcp"],
                  "protocols": ["tcp"], "resources": ["localhost:{{_sbx.Port}}"] }] }] }
            """);

        Assert.Empty(await CheckBuildAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("NAME  TYPE  DECISION")]
    public async Task Assert_rules_that_cannot_be_read_lose_the_sandbox(string listed)
    {
        _sbx.WriteRules(listed);

        Assert.Contains("rules of the sandbox cannot be read", await CheckBuildAsync());
    }

    private static async Task AnswerOnceAsync(TcpListener listener, string status)
    {
        using TcpClient client = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        await using StreamWriter writer = new StreamWriter(client.GetStream());
        await writer.WriteAsync($"HTTP/1.1 {status}\r\n\r\n");
    }

    // A program that another test is starting holds a copy of the closed listener for a moment.
    private void AssertNobodyListens() =>
        Assert.True(
            SpinWait.SpinUntil(() => CanListen(_sbx.Port, SocketError.AddressAlreadyInUse), TimeToFreeThePort),
            $"Port {_sbx.Port} is still taken.");

    private static bool CanListen(int port, SocketError refusal)
    {
        using TcpListener listener = new TcpListener(IPAddress.Loopback, port);
        try
        {
            listener.Start();
            return true;
        }
        catch (SocketException exception) when (exception.SocketErrorCode == refusal)
        {
            return false;
        }
    }

    private Task<string> CheckBuildAsync() => CheckAsync(new None(_sbx.Port));

    private Task<string> CheckAsync(SandboxNetwork network) => CheckAsync(SharedFolder, network);

    private async Task<string> CheckAsync(string shared, SandboxNetwork network)
    {
        const string sandbox = "shed";
        TestFile.Write(Path.Combine(shared, CodeFile), "// late fee");
        SandboxProgram program = _sbx.CreateProgram();
        string[] deny = network is None ? ["--deny-network", $"localhost:{_sbx.Port}"] : [];
        await program.RunAsync(["create", "shell", shared, "--name", sandbox, .. deny]);
        return await new SandboxChecks(program, ["AGENTS.md", ".claude", ".config/goose"])
            .FindOpeningAsync(sandbox, new SandboxSpec(shared, network));
    }
}
