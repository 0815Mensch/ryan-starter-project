using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class CheckReusingBuildHostTests : IDisposable
{
    private const string Hook = ".githooks/check";

    private const string Menu = "src/Menu.cs";

    private static readonly string[] CheckTheHook = [Hook];

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-reused-checks");

    private readonly List<string> _built = [];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Assert_the_same_files_and_command_are_built_once_and_give_the_same_result()
    {
        CheckReusingBuildHost host = CreateHost();

        BuildRun first = await CheckAsync(host, WriteCopy("first", Menu, "soup"));
        BuildRun second = await CheckAsync(host, WriteCopy("second", Menu, "soup"));

        Assert.Single(_built);
        Assert.Same(first, second);
    }

    [Theory]
    [InlineData(Menu, "stew")]
    [InlineData(Hook, "exit 1")]
    public async Task Assert_other_content_or_another_hidden_file_is_built_again(string path, string text)
    {
        CheckReusingBuildHost host = CreateHost();

        await CheckAsync(host, WriteCopy("first", Menu, "soup"));
        await CheckAsync(host, WriteCopy("second", path, text));

        Assert.Equal(2, _built.Count);
    }

    [Fact]
    public async Task Assert_a_renamed_file_is_built_again()
    {
        CheckReusingBuildHost host = CreateHost();

        await CheckAsync(host, WriteCopy("first", "src/Lunch.cs", "stew"));
        await CheckAsync(host, WriteCopy("second", "src/Dinner.cs", "stew"));

        Assert.Equal(2, _built.Count);
    }

    [Fact]
    public async Task Assert_another_command_on_the_same_files_is_built_again()
    {
        CheckReusingBuildHost host = CreateHost();
        string copy = WriteCopy("first", Menu, "soup");

        await CheckAsync(host, copy);
        await host.RunAsync(copy, CreateRequest(copy) with { Arguments = ["build"] });

        Assert.Equal(2, _built.Count);
    }

    [Fact]
    public async Task Assert_the_git_folder_does_not_count()
    {
        CheckReusingBuildHost host = CreateHost();
        string copy = WriteCopy("first", Menu, "soup");

        await CheckAsync(host, copy);
        TestFile.Write(path: Path.Combine(copy, ".git", "index"), text: "another index");
        await CheckAsync(host, copy);

        Assert.Single(_built);
    }

    [Fact]
    public async Task Assert_a_build_stopped_at_its_time_limit_is_run_again()
    {
        CheckReusingBuildHost host = CreateHost(new Ran(new TimedOut(Output: "", Errors: "")));
        string copy = WriteCopy("first", Menu, "soup");

        await CheckAsync(host, copy);
        await CheckAsync(host, copy);

        Assert.Equal(2, _built.Count);
    }

    [Fact]
    public async Task Assert_a_build_with_a_sign_of_trouble_of_the_computer_is_run_again()
    {
        CheckReusingBuildHost host = CreateHost(new Ran(new Finished(ExitCode: 1, Output: "Killed", Errors: "")));
        string copy = WriteCopy("first", Menu, "soup");

        await CheckAsync(host, copy);
        await CheckAsync(host, copy);

        Assert.Equal(2, _built.Count);
    }

    private CheckReusingBuildHost CreateHost() =>
        CreateHost(new Ran(new Finished(ExitCode: 1, Output: "a red test", Errors: "")));

    private CheckReusingBuildHost CreateHost(BuildRun answer) => new CheckReusingBuildHost(new MockBuildHost(command =>
    {
        _built.Add(command.Folder);
        return Task.FromResult(answer);
    }));

    private string WriteCopy(string name, string path, string text)
    {
        string copy = Path.Combine(_folder.Path, name);
        TestFile.Write(path: Path.Combine(copy, Hook), text: "exit 0");
        TestFile.Write(path: Path.Combine(copy, Menu), text: "soup");
        TestFile.Write(path: Path.Combine(copy, path), text: text);
        return copy;
    }

    private static ProcessRequest CreateRequest(string copy) => new ProcessRequest(
        FileName: "sh",
        Arguments: CheckTheHook,
        Environment: new Dictionary<string, string>(),
        Folder: copy,
        Input: "",
        TimeLimit: TimeSpan.FromMinutes(1));

    private static Task<BuildRun> CheckAsync(CheckReusingBuildHost host, string copy) =>
        host.RunAsync(copy, CreateRequest(copy));
}
