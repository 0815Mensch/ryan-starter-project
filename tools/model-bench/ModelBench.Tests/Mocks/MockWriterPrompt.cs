using ModelBench.Copies;

namespace ModelBench.Tests.Mocks;

internal static class MockWriterPrompt
{
    public const string Text = "Work on the ticket below.";

    public static void Write(RepositoryFiles files) =>
        TestFile.Write(Path.Combine(files.BenchFolder, "writer.md"), Text);
}
