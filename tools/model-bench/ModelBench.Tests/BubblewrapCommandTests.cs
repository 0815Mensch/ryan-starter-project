using ModelBench.Bubblewrap;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class BubblewrapCommandTests
{
    [Theory]
    [InlineData("echo 'late fee' \"$((40 + 2))\" \\\\ `echo tool`")]
    [InlineData("printf '%s\\n' \"it's due\"\necho 'second line' | tail -n 1")]
    [InlineData("exit 7")]
    public async Task Assert_a_wrapped_command_keeps_its_quotes(string command)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "env is not on the PATH of Windows.");
        ShellWrapper wrapper = new ShellWrapper(["env", "SHELF=the carpenter's"]);

        ProcessOutcome wrapped = await RunInShellAsync(wrapper.Wrap(command));

        Assert.Equal(await RunInShellAsync(command), wrapped);
    }

    [Fact]
    public async Task Assert_a_word_with_a_quote_arrives_whole()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "env is not on the PATH of Windows.");
        ShellWrapper wrapper = new ShellWrapper(["env", "SHELF=the carpenter's $HOME"]);

        ProcessOutcome wrapped = await RunInShellAsync(wrapper.Wrap("echo \"$SHELF\""));

        Assert.Equal("the carpenter's $HOME\n", wrapped.Output);
    }

    [Fact]
    public void Assert_without_a_wrapper_the_command_stays_as_it_is() =>
        Assert.Equal("echo 'late fee'", ShellWrapper.None.Wrap("echo 'late fee'"));

    [Fact]
    public void Assert_the_own_temporary_folder_wins_over_the_one_of_a_build()
    {
        IReadOnlyList<string> words = new BubblewrapCommand("/shed/packages").ListWords(
            SharedFolders.OfBuild("/shed/work/copy"),
            new Dictionary<string, string> { ["TMPDIR"] = "/shed/work/temporary", ["SHELF"] = "oak" });

        string text = string.Join(' ', words);
        Assert.Contains("--setenv TMPDIR /tmp", text, StringComparison.Ordinal);
        Assert.Contains("--setenv SHELF oak", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/shed/work/temporary", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_without_HOME_the_profile_of_the_user_stays_hidden()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Bubblewrap builds only on Linux.");
        using TemporaryFolder packages = TemporaryFolder.Create("test-packages");

        string why = await LoseBuildInProfileAsync(new Dictionary<string, string>
        {
            ["NUGET_PACKAGES"] = packages.Path,
        });

        Assert.StartsWith($"The temporary folder lies inside {Profile},", why, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_without_HOME_no_NuGet_packages_are_looked_for_beside_the_runner()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Bubblewrap builds only on Linux.");

        string why = await LoseBuildInProfileAsync(new Dictionary<string, string>());

        Assert.DoesNotContain(Path.GetFullPath(Path.Combine(".nuget", "packages")), why, StringComparison.Ordinal);
    }

    private static string Profile => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    // A copy inside the profile is refused before bubblewrap starts, so this needs none.
    private static async Task<string> LoseBuildInProfileAsync(Dictionary<string, string> userVariables)
    {
        using MockRepository repository = MockRepository.Create("\n");
        string copy = Path.Combine(Profile, "no-such-copy");
        BubblewrapBuildHost host = new BubblewrapBuildHost(repository.Files, repository.Files.Root, userVariables);
        ProcessRequest build = new ProcessRequest(
            FileName: "true",
            Arguments: [],
            Environment: new Dictionary<string, string>(),
            Folder: copy,
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(1));

        return Assert.IsType<Lost>(await host.RunAsync(copy, build)).Why;
    }

    private static Task<ProcessOutcome> RunInShellAsync(string command) =>
        ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "bash",
            Arguments: ["-c", command],
            Environment: new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" },
            Folder: Path.GetTempPath(),
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(1)));
}
