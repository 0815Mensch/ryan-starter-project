using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GitSettingsTests : IDisposable
{
    private const string ChangedByTheModel = "[core]\nsshCommand = axe\n";

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-git-settings");

    public void Dispose() => _work.Dispose();

    [Fact]
    public void Assert_the_runner_writes_its_settings_outside_the_folder_a_sandbox_shares()
    {
        string settings = WriteSettings();

        Assert.True(File.Exists(settings), "There are no git settings.");
        Assert.Empty(Directory.EnumerateFileSystemEntries(_work.Path));
    }

    [Fact]
    public void Assert_the_settings_are_gone_with_their_folder()
    {
        string settings = WriteSettings();

        _work.Dispose();

        Assert.False(Path.Exists(Path.GetDirectoryName(settings)), "The git settings were left behind.");
    }

    [Fact]
    public void Assert_emptying_the_folder_of_a_stopped_run_removes_its_settings()
    {
        string settings = WriteSettings();

        TemporaryFolder.Empty(_work.Path);

        Assert.False(Path.Exists(Path.GetDirectoryName(settings)), "The git settings were left behind.");
    }

    [Fact]
    public async Task Assert_each_local_session_gets_a_new_copy_of_the_settings_in_its_home()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync("gpt-oss:20b/gpt-oss:20b@think");
        Queue<string> replies = new Queue<string>(
            ["Done.", MockReviewedRun.FindsFault, "Fixed.", MockReviewedRun.FindsNothing]);
        List<string> names = [];
        run.Work = call =>
        {
            string settings = ReadSettingsFile(call.Command);
            Assert.StartsWith(call.Command.Environment["CLAUDE_CONFIG_DIR"], settings, StringComparison.Ordinal);
            names.Add(Git.Run(call.Command.Folder, call.Command.Environment, "config", "user.name").Trim());
            File.WriteAllText(settings, ChangedByTheModel);
            return call.AnswerAsync(replies.Dequeue());
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["bench", "bench", "bench", "bench"], names);
        Assert.Equal(ReadSettingsFile(run.Sandbox.Commands[0]), ReadSettingsFile(run.Sandbox.Commands[2]));
        Assert.Equal("Clean", result.ReviewVerdict);
    }

    private static string ReadSettingsFile(ProcessRequest command) => command.Environment[Git.SettingsVariable];

    private string WriteSettings() => Git.CreateBenchEnvironment(_work)[Git.SettingsVariable];
}
