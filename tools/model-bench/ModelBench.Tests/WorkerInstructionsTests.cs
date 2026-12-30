using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class WorkerInstructionsTests
{
    private const string Keep = "## Keep calls small";

    public static TheoryData<string> Broken => new TheoryData<string>(
        Lines("# Agent instructions", "", "## Keep calls small", "", "- Read only what you need."),
        Lines(MockRepository.InstructionsStartLine, "", MockRepository.InstructionsStartLine, "", Keep),
        Lines(
            MockRepository.InstructionsStartLine,
            "",
            "## First session (delete when setup is done)",
            "",
            "## First session (again)",
            "",
            Keep));

    [Fact]
    public void Assert_the_start_line_and_the_first_session_go_and_the_rest_stays()
    {
        string stripped = WorkerInstructions.Strip(MockRepository.Instructions);

        Assert.Equal(
            Lines(
                "# Agent instructions",
                "",
                "For any coding assistant and model working in this repository.",
                "",
                Keep,
                "",
                "- Every call re-reads the whole context, so read only the part of a file you need."),
            stripped);
    }

    [Fact]
    public void Assert_a_project_without_the_first_session_keeps_the_rest()
    {
        string text = Lines(
            "# Agent instructions",
            "",
            MockRepository.InstructionsStartLine,
            "",
            Keep,
            "",
            "- Read only what you need.");

        Assert.Equal(
            Lines("# Agent instructions", "", Keep, "", "- Read only what you need."),
            WorkerInstructions.Strip(text));
    }

    [Fact]
    public void Assert_line_ends_come_out_as_lf()
    {
        string start = MockRepository.InstructionsStartLine;
        string text = $"# Agent instructions\r\n\r\n{start}\r\n\r\n{Keep}\r\n";

        Assert.Equal($"# Agent instructions\n\n{Keep}\n", WorkerInstructions.Strip(text));
    }

    [Theory]
    [MemberData(nameof(Broken))]
    public void Assert_a_file_without_the_start_line_once_or_the_section_at_most_once_fails_loudly(string text)
    {
        Assert.Throws<InvalidOperationException>(() => WorkerInstructions.Strip(text));
    }

    [Fact]
    public void Assert_the_real_agents_file_still_holds_the_start_line()
    {
        RepositoryFiles files = new RepositoryFiles(Fixture.Locate("../../../.."));
        string real = File.ReadAllText(Path.Combine(files.Root, WorkerInstructions.FileName));

        string stripped = WorkerInstructions.Strip(real);

        Assert.DoesNotContain("\"Start as master session", stripped, StringComparison.Ordinal);
    }

    // Each line ends with a line end, as a file does.
    private static string Lines(params string[] lines) => string.Concat(lines.Select(line => line + "\n"));
}
