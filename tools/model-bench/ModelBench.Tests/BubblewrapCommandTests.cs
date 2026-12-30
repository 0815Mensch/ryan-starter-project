using ModelBench.Bubblewrap;
using ModelBench.Guard;
using ModelBench.Sessions;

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

    private static Task<ProcessOutcome> RunInShellAsync(string command) =>
        ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "bash",
            Arguments: ["-c", command],
            Environment: new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" },
            Folder: Path.GetTempPath(),
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(1)));
}
