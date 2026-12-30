using System.Runtime.InteropServices;
using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class DotnetFoldersTests : IDisposable
{
    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-dotnet");

    private readonly PathScope _scope;

    public DotnetFoldersTests()
    {
        Directory.CreateDirectory(Path.Combine(_workFolder.Path, "copy"));
        _scope = new PathScope(WorkFolder: _workFolder.Path, SessionOutputFolder: "", IsShellClosedIn: false);
    }

    public void Dispose() => _workFolder.Dispose();

    [Theory]
    [InlineData("ls /usr/share/dotnet/packs/Microsoft.NETCore.App.Ref /usr/lib/dotnet/packs/x ~/.dotnet/packs/x")]
    [InlineData("ls /usr/lib/dotnet")]
    [InlineData("cat $HOME/.dotnet/sdk/x | head -n 5")]
    [InlineData("grep -rn Span /usr/lib/dotnet/packs 2>/dev/null | wc -l")]
    [InlineData("cd src && tail /usr/lib/dotnet/sdk/x && sha256sum /usr/share/dotnet/x")]
    public void Assert_commands_that_read_the_dotnet_folders_pass(string command) =>
        Assert.Empty(FindInCommand(command));

    [Theory]
    [InlineData("Read", """{"file_path":"/usr/lib/dotnet/packs/x.xml"}""")]
    [InlineData("Glob", """{"pattern":"**/*.dll","path":"/usr/lib/dotnet/packs"}""")]
    [InlineData("Glob", """{"pattern":"/usr/share/dotnet/shared/**"}""")]
    [InlineData("Grep", """{"pattern":"Span","path":"~/.dotnet/packs"}""")]
    public void Assert_file_tools_that_read_the_dotnet_folders_pass(string tool, string input) =>
        Assert.Empty(Find(tool, input));

    [Fact]
    public void Assert_the_folder_of_the_running_dotnet_can_be_read() =>
        Assert.Empty(FindFile("Read", Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "System.dll")));

    [Fact]
    public void Assert_a_dotnet_installed_elsewhere_is_a_root()
    {
        string root = Path.Combine(_workFolder.Path, "installed");
        string runtime = Path.Combine(root, "shared", "Microsoft.NETCore.App", "10.0.0") + Path.DirectorySeparatorChar;

        Assert.Contains(root, DotnetFolders.ListRoots(runtime));
    }

    [Theory]
    [InlineData("Edit", "/usr/lib/dotnet/packs/x")]
    [InlineData("Write", "/usr/share/dotnet/x")]
    [InlineData("Read", "/usr/lib/dotnet-other/x")]
    [InlineData("Read", "/usr/lib/dotnet/../x")]
    [InlineData("Read", "~/.dotnet")]
    [InlineData("Read", "~/.dotnet/tools/x")]
    [InlineData("Read", "~/.dotnet/packs/../tools/x")]
    public void Assert_other_use_of_the_dotnet_folders_by_a_file_tool_is_found(string tool, string path) =>
        Assert.Equal([$"{tool}: {path}"], FindFile(tool, path));

    [Theory]
    [InlineData("rm /usr/lib/dotnet/x", "/usr/lib/dotnet/x")]
    [InlineData("cp /usr/lib/dotnet/x src", "/usr/lib/dotnet/x")]
    [InlineData("cp src/x /usr/lib/dotnet/x", "/usr/lib/dotnet/x")]
    [InlineData("cat src/x > /usr/lib/dotnet/x", "/usr/lib/dotnet/x")]
    [InlineData("ls src; mkdir /usr/lib/dotnet/x", "/usr/lib/dotnet/x")]
    [InlineData("cd /usr/lib/dotnet && rm x", "/usr/lib/dotnet")]
    [InlineData("find /usr/lib/dotnet -delete", "/usr/lib/dotnet")]
    [InlineData("dotnet build -o /usr/lib/dotnet/x", "/usr/lib/dotnet/x")]
    public void Assert_other_use_of_the_dotnet_folders_in_a_command_is_found(string command, string path) =>
        Assert.Equal([$"Bash: {path}"], FindInCommand(command));

    private IReadOnlyList<string> FindFile(string tool, string path) =>
        Find(tool, JsonSerializer.Serialize(new { file_path = path }));

    private IReadOnlyList<string> FindInCommand(string command) =>
        Find("Bash", JsonSerializer.Serialize(new { command }));

    private IReadOnlyList<string> Find(string tool, string input) =>
        OutsidePaths.FindInCalls(
            [new ToolCall(Id: "1", Name: tool, Input: JsonSerializer.Deserialize<JsonElement>(input))],
            _scope);
}
