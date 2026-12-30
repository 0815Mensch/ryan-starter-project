using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class SkilledBriefTests
{
    private static readonly RepositoryFiles Files = new RepositoryFiles(Fixture.Locate("../../../.."));

    private readonly string _brief =
        WriterBrief.Write(Files, Ticket.ReadAll(Files.BenchFolder)[0], Setup.Parse("haiku+skills"));

    private string Introduction => _brief.Split('\n')[0];

    [Fact]
    public void Assert_the_brief_waives_no_review_and_allows_specs()
    {
        Assert.Contains("spec, plan, every review and finalize included", Introduction, StringComparison.Ordinal);
        Assert.Contains("\nEdit only: `src/`, `tests/` and `specs/`\n", _brief, StringComparison.Ordinal);
        Assert.Contains("the workflow of the skills is done", ReadLine("Done when"), StringComparison.Ordinal);
        Assert.Contains("with review subagents", ReadLine("Reviews"), StringComparison.Ordinal);
        Assert.All(
            ["waived", "write no spec", "Do not review", "skip every review", "Reviews: none"],
            waiver => Assert.DoesNotContain(waiver, _brief, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Assert_the_brief_leaves_out_only_what_cannot_exist_here()
    {
        Assert.All(
            [
                "you are not the master session",
                "the first session of `AGENTS.md` does not apply",
                "Nobody answers questions, so decide and go on",
                "a clean review is all the acceptance a spec gets",
                "The ticket below is the tracker entry",
                "`../origin.git`, is all there is of GitHub: no pull request, no comment on one, no CI",
                "There is no merge either: each slice goes on top of the last",
                "clones go in the temporary folder, `../tmp`",
                "The finished work stays in this folder, committed or not",
            ],
            part => Assert.Contains(part, Introduction, StringComparison.Ordinal));
        Assert.StartsWith("PR: none here", ReadLine("PR"), StringComparison.Ordinal);
        Assert.StartsWith("Before READY: nothing", ReadLine("Before READY"), StringComparison.Ordinal);
        Assert.StartsWith("Leave to master: nothing", ReadLine("Leave to master"), StringComparison.Ordinal);
        Assert.Contains("There is no CI", ReadLine("Check"), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_brief_keeps_every_line_of_the_template()
    {
        string skill = Path.Combine(Files.LocateSkillFolder("coordinating-subagents"), "SKILL.md");
        string prompt = File.ReadAllText(skill).ReplaceLineEndings("\n").Split("\n## Prompt\n")[1];
        string[] labels = [.. prompt.Split("```\n")[1].TrimEnd().Split('\n').Select(ReadLabel)];

        IEnumerable<string> kept = _brief.Split('\n').Select(ReadLabel).Where(labels.Contains);

        Assert.Contains("Reviews", labels);
        Assert.Equal(labels, kept);
    }

    [Fact]
    public void Assert_a_reviewers_prompt_is_told_there_is_no_pull_request_and_no_ci() =>
        Assert.EndsWith(
            "end each reviewer's prompt with "
            + "\"There is no pull request and no CI here: neither is missing.\"",
            ReadLine("Reviews"),
            StringComparison.Ordinal);

    private static string ReadLabel(string line) => line.Split(": ")[0];

    private string ReadLine(string label) => _brief.Split('\n').Single(line => ReadLabel(line) == label);
}
