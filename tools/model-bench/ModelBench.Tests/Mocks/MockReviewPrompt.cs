using ModelBench.Copies;

namespace ModelBench.Tests.Mocks;

internal static class MockReviewPrompt
{
    public const string Text = "Review the change.";

    public static void Write(RepositoryFiles files) =>
        TestFile.Write(Path.Combine(files.BenchFolder, "review.md"), Text);
}
