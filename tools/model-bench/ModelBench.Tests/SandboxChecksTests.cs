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

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-checks");

    private readonly MockSbx _sbx;

    private readonly int _port = FindFreePort();

    public SandboxChecksTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock sbx is a shell script.");
        _sbx = new MockSbx();
        _sbx.AllowOnly(_port);
    }

    private string FolderAbove => Path.Combine(_folder.Path, "work");

    private string SharedFolder => Path.Combine(FolderAbove, "copy");

    public void Dispose()
    {
        _sbx.Dispose();
        _folder.Dispose();
    }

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
        using TcpListener proxy = new TcpListener(IPAddress.Loopback, _port);
        proxy.Start();
        Task answering = AnswerOnceAsync(proxy, "204 No Content");

        Assert.Empty(await CheckBuildAsync());

        await answering;
        Assert.Equal("204", _sbx.StatusOutside);
    }

    [Fact]
    public async Task Assert_an_open_proxy_port_loses_a_build_sandbox()
    {
        _sbx.IgnoreDenyRules();

        Assert.Contains($"port {_port} of the computer gave the status '200'", await CheckBuildAsync());
    }

    [Fact]
    public async Task Assert_an_answering_proxy_leaves_a_session_sandbox_without_an_opening()
    {
        using TcpListener proxy = new TcpListener(IPAddress.Loopback, _port);
        proxy.Start();
        Task answering = AnswerOnceAsync(proxy, "200 OK");

        Assert.Empty(await CheckAsync(new ProxyOnly(_port)));

        await answering;
    }

    [Fact]
    public async Task Assert_a_closed_proxy_port_loses_a_session_sandbox() =>
        Assert.Contains(
            $"port {_port} of the computer gave the status '000', not 200",
            await CheckAsync(new ProxyOnly(_port)));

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
    public async Task Assert_a_visible_file_outside_loses_the_sandbox()
    {
        _sbx.ShareTheFolderAbove();

        Assert.Contains("a file outside the shared folder, can be seen", await CheckBuildAsync());
        Assert.Equal([SharedFolder], Directory.EnumerateFileSystemEntries(FolderAbove));
    }

    [Fact]
    public async Task Assert_instruction_files_above_the_shared_folder_are_removed()
    {
        string root = _sbx.LocateInside("/");
        TestFile.Write(Path.Combine(root, "agents.MD"), "rules");
        TestFile.Write(Path.Combine(root, "tmp", ".Claude", "settings.json"), "{}");
        TestFile.Write(Path.Combine(root, "AGENTS.md.txt"), "notes");
        TestFile.Write(Path.Combine(SharedFolder, "AGENTS.md"), "rules of the project");

        Assert.Empty(await CheckBuildAsync());

        Assert.False(File.Exists(Path.Combine(root, "agents.MD")));
        Assert.False(Directory.Exists(Path.Combine(root, "tmp", ".Claude")));
        Assert.False(File.Exists(_sbx.LocateInside(Path.Combine(FolderAbove, "AGENTS.md"))));
        Assert.True(File.Exists(Path.Combine(root, "AGENTS.md.txt")));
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

        string opening = await CheckAsync(shared, new None(_port));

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
        _sbx.Allow(network.Replace("{0}", $"{_port}", StringComparison.Ordinal), http);

        Assert.Contains($"must be localhost:{_port}, found: ", await CheckBuildAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("NAME  TYPE  DECISION")]
    public async Task Assert_rules_that_cannot_be_read_lose_the_sandbox(string listed)
    {
        _sbx.WriteRules(listed);

        Assert.Contains("rules of the sandbox cannot be read", await CheckBuildAsync());
    }

    private static int FindFreePort()
    {
        using TcpListener listener = new TcpListener(IPAddress.Loopback, port: 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task AnswerOnceAsync(TcpListener listener, string status)
    {
        using TcpClient client = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        await using StreamWriter writer = new StreamWriter(client.GetStream());
        await writer.WriteAsync($"HTTP/1.1 {status}\r\n\r\n");
    }

    private void AssertNobodyListens()
    {
        using TcpListener listener = new TcpListener(IPAddress.Loopback, _port);
        listener.Start();
    }

    private Task<string> CheckBuildAsync() => CheckAsync(new None(_port));

    private Task<string> CheckAsync(SandboxNetwork network) => CheckAsync(SharedFolder, network);

    private async Task<string> CheckAsync(string shared, SandboxNetwork network)
    {
        const string sandbox = "shed";
        TestFile.Write(Path.Combine(shared, CodeFile), "// late fee");
        SandboxProgram program = _sbx.CreateProgram();
        string[] deny = network is None ? ["--deny-network", $"localhost:{_port}"] : [];
        await program.RunAsync(["create", "shell", shared, "--name", sandbox, .. deny]);
        return await new SandboxChecks(program, ["AGENTS.md", ".claude"])
            .FindOpeningAsync(sandbox, new SandboxSpec(shared, network));
    }
}
