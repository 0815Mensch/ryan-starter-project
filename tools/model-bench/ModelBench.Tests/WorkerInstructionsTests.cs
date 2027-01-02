using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class WorkerInstructionsTests
{
    private const string Keep = "## Keep calls small";

    private const string AskedLine =
        "- Send no messages. Your last turn ends as your first message asks, and nothing follows it.";

    public static TheoryData<string> Broken => new TheoryData<string>(
        Lines("# Agent instructions", "", Keep, "", MockRepository.LastLineBullet),
        Lines(
            MockRepository.InstructionsStartLine,
            "",
            MockRepository.InstructionsStartLine,
            "",
            Keep,
            MockRepository.LastLineBullet),
        Lines(
            MockRepository.InstructionsStartLine,
            "",
            "## First session (delete when setup is done)",
            "",
            "## First session (again)",
            "",
            Keep,
            MockRepository.LastLineBullet),
        Lines(MockRepository.InstructionsStartLine, "", Keep),
        Lines(
            MockRepository.InstructionsStartLine,
            "",
            Keep,
            MockRepository.LastLineBullet,
            MockRepository.LastLineBullet));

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
                "- Every call re-reads the whole context, so read only the part of a file you need.",
                "",
                AskedLine),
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
            MockRepository.LastLineBullet);

        Assert.Equal(
            Lines("# Agent instructions", "", Keep, "", AskedLine),
            WorkerInstructions.Strip(text));
    }

    [Fact]
    public void Assert_line_ends_come_out_as_lf()
    {
        string start = MockRepository.InstructionsStartLine;
        string text = $"# Agent instructions\r\n\r\n{start}\r\n\r\n{MockRepository.LastLineBullet}\r\n";

        Assert.Equal($"# Agent instructions\n\n{AskedLine}\n", WorkerInstructions.Strip(text));
    }

    [Theory]
    [MemberData(nameof(Broken))]
    public void Assert_a_file_without_a_needed_line_once_or_with_two_first_sessions_fails_loudly(string text)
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

    [Fact]
    public void Assert_the_real_agents_file_asks_for_no_reply_of_its_own()
    {
        RepositoryFiles files = new RepositoryFiles(Fixture.Locate("../../../.."));
        string real = File.ReadAllText(Path.Combine(files.Root, WorkerInstructions.FileName));

        string stripped = WorkerInstructions.Strip(real);

        Assert.DoesNotContain("READY <PR URL>", stripped, StringComparison.Ordinal);
        Assert.Contains(
            "Your last turn ends as your first message asks, and nothing follows it.",
            stripped,
            StringComparison.Ordinal);
    }

    private static string Lines(params string[] lines) => string.Concat(lines.Select(line => line + "\n"));
}
