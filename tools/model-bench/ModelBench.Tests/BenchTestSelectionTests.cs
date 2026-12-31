using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class BenchTestSelectionTests : IDisposable
{
    private const string SkipsBenchTests = "model-bench";

    private static readonly string Repository = Fixture.Locate("../../../..");

    private readonly TemporaryFolder _checkout = TemporaryFolder.Create("test-selection");

    private readonly TemporaryFolder _settings = TemporaryFolder.Create("test-selection-settings");

    public static TheoryData<string> PathsTheCodeNames => new TheoryData<string>(
        SkillCopy.Paths.Select(LocateChangedFile).Concat(RepositoryFiles.BuildRuleNames));

    public void Dispose()
    {
        _checkout.Dispose();
        _settings.Dispose();
    }

    [Theory]
    [MemberData(nameof(PathsTheCodeNames))]
    public async Task Assert_a_pull_request_that_changes_a_file_the_code_names_runs_the_benchmark_tests(string path)
    {
        Assert.Equal("", await SelectSkippedAsync(path));
    }

    [Fact]
    public async Task Assert_a_pull_request_that_changes_another_file_skips_the_benchmark_tests()
    {
        Assert.Equal(SkipsBenchTests, await SelectSkippedAsync("docs/note.md"));
    }

    private static string LocateChangedFile(string path) =>
        Directory.Exists(Path.Combine(Repository, path)) ? $"{path}/new-file" : path;

    private async Task<string> SelectSkippedAsync(string changedFile)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The selection is a shell script that only CI asks this.");
        IReadOnlyDictionary<string, string> settings = Git.CreateBenchEnvironment(_settings);
        string Run(params string[] arguments) => Git.Run(_checkout.Path, settings, arguments);
        Run("init", "--quiet");
        Run("commit", "--quiet", "--allow-empty", "--message", "base");
        Run("checkout", "--quiet", "-b", "head");
        TestFile.Write(Path.Combine(_checkout.Path, changedFile), "changed\n");
        Run("add", "--all", "--force");
        Run("commit", "--quiet", "--message", "head");
        string head = Run("rev-parse", "HEAD").Trim();
        Run("checkout", "--quiet", "main");
        Run("merge", "--quiet", "--no-ff", "--no-edit", head);

        Dictionary<string, string> environment = new Dictionary<string, string>(settings)
        {
            ["PATH"] = UserEnvironment.Read()["PATH"],
            ["CHECK_BENCH_PR_HEAD"] = head,
        };
        Finished finished = Assert.IsType<Finished>(await ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "sh",
            Arguments: [Path.Combine(Repository, ".githooks/select-tests.sh")],
            Environment: environment,
            Folder: _checkout.Path,
            Input: "",
            TimeLimit: GraderFixture.Generous)));
        Assert.True(finished.ExitCode == 0, finished.Errors);
        return finished.Output.Trim();
    }
}
