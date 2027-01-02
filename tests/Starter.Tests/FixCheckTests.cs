namespace Starter.Tests;

public sealed class FixCheckTests : IDisposable
{
    private const string ToolFile = "fix-check/FixCheck.cs";
    private const string ReviewFile = "review.md";

    private readonly ReviewedRepository _repository = ReviewedRepository.Create();

    public void Dispose() => _repository.Dispose();

    [Theory]
    [InlineData(ReviewedRepository.FeeAsFixed, ReviewFile, "word for word\n", 0)]
    [InlineData(ReviewedRepository.FeeAsReviewed, ReviewFile, "not word for word: nothing changed\n", 1)]
    [InlineData(ReviewedRepository.FeeAsFixed, "missing.md", "not word for word: ", 1)]
    public void Assert_the_script_answers_with_one_line_and_the_exit_code(
        string content,
        string reviewFile,
        string answer,
        int exitCode)
    {
        _repository.Write(ReviewedRepository.FeeFile, content);
        _repository.Commit();
        _repository.Write(
            ReviewFile,
            ReviewedRepository.Review(ReviewedRepository.Finding("Critical", ReviewedRepository.FeeFix)));

        ProgramRun run = RunTool("HEAD~1", reviewFile);

        Assert.StartsWith(answer, run.Output.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Single(run.Output.TrimEnd().Split('\n'));
        Assert.Equal(exitCode, run.ExitCode);
    }

    [Fact]
    public void Assert_the_script_without_a_review_file_confirms_nothing()
    {
        ProgramRun run = RunTool("HEAD");

        Assert.Contains("Usage:", run.Errors, StringComparison.Ordinal);
        Assert.Equal(1, run.ExitCode);
    }

    private ProgramRun RunTool(params string[] arguments) =>
        ProgramRun.Start(ToolLauncher.PrepareStart(ToolFile, _repository.Folder, arguments));
}
