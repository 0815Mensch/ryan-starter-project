using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SkilledBriefTests
{
    private static readonly RepositoryFiles Files = new RepositoryFiles(Fixture.Locate("../../../.."));

    private const string NoteStart = "Your shell may refuse commands that the skills ask for. Do this instead:";

    private readonly string _brief = Write("haiku+skills-continuous");

    private string Introduction => _brief.Split('\n')[0];

    [Fact]
    public void Assert_the_brief_waives_no_review()
    {
        Assert.Contains("plan, code, every review and finalize included", Introduction, StringComparison.Ordinal);
        Assert.Contains("\nEdit only: `src/`, `tests/` and `specs/`\n", _brief, StringComparison.Ordinal);
        Assert.Contains("the workflow of the skills is done", ReadLine("Done when"), StringComparison.Ordinal);
        Assert.Contains("with review subagents", ReadLine("Reviews"), StringComparison.Ordinal);
        Assert.All(
            ["waived", "Do not review", "skip every review", "Reviews: none"],
            waiver => Assert.DoesNotContain(waiver, _brief, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Assert_the_brief_names_the_approved_spec_and_asks_for_none()
    {
        string spec = $"`specs/{Ticket.ReadAll(Files.BenchFolder)[0].Name}/spec.md`";

        Assert.All(
            [
                $"The spec at {spec} is approved: write no spec, ask for no spec review",
                "A small change's plan goes under `## Plan` in that file and needs no review of its own",
                "as any worker does from that spec on",
            ],
            part => Assert.Contains(part, Introduction, StringComparison.Ordinal));
        Assert.StartsWith($"Read: {spec}, the approved spec; ", ReadLine("Read"), StringComparison.Ordinal);
        Assert.Contains($"every acceptance criterion of {spec}", ReadLine("Done when"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("haiku+skills")]
    [InlineData("haiku+skills-continuous")]
    [InlineData("gpt-oss:20b+skills")]
    public void Assert_the_brief_says_to_keep_every_criterions_number_and_words(string setup) =>
        Assert.Contains(
            "change nothing in what it asks for, and keep every criterion's number and words, at finalize too",
            Write(setup),
            StringComparison.Ordinal);

    [Fact]
    public void Assert_the_brief_leaves_out_only_what_cannot_exist_here()
    {
        Assert.All(
            [
                "you are not the master session",
                "the first session of `AGENTS.md` does not apply",
                "Nobody answers questions, so decide and go on",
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
    public void Assert_the_brief_does_not_name_the_master_sessions_start_line()
    {
        Assert.All(
            ["starting as one", "Start as master session", "says about starting"],
            phrase => Assert.DoesNotContain(phrase, _brief, StringComparison.OrdinalIgnoreCase));
        Assert.Contains("you are not the master session.", Introduction, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_brief_keeps_every_line_of_the_template() => AssertKeepsTheTemplate(_brief);

    [Theory]
    [InlineData("haiku+skills")]
    [InlineData("haiku+skills-continuous")]
    public void Assert_both_briefs_stop_only_for_a_file_outside_what_may_be_edited(string setup) =>
        Assert.All(
            [Write(setup), WriteSpec(setup)],
            brief => Assert.Equal(
                "Stop and end with `BLOCKED` if: a file outside \"Edit only\" must change",
                ReadLine(brief, "Stop and end with `BLOCKED` if")));

    [Theory]
    [InlineData("haiku+skills")]
    [InlineData("haiku+skills-continuous")]
    public void Assert_the_spec_brief_keeps_every_line_of_the_template(string setup) =>
        AssertKeepsTheTemplate(WriteSpec(setup));

    [Fact]
    public void Assert_only_a_continuous_spec_writer_is_told_what_to_tell_its_reviewers()
    {
        string line = $"`The spec was written from the ticket in specs/{FirstTicket.Name}/ticket.md.` "
            + "and `The spec leaves out Plan on purpose.`";

        string continuous = ReadLine(WriteSpec("haiku+skills-continuous"), "Reviews");
        string handoff = ReadLine(WriteSpec("haiku+skills"), "Reviews");

        Assert.EndsWith(line, continuous, StringComparison.Ordinal);
        Assert.DoesNotContain(line, handoff, StringComparison.Ordinal);
        Assert.Contains("`REVIEW <kind>; <spec path>; <range>`", handoff, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(BuildPlace.Sandbox, true)]
    [InlineData(BuildPlace.Bubblewrap, false)]
    public void Assert_a_spec_writer_gets_the_shell_note_as_a_writer_does(BuildPlace place, bool isNoted) =>
        Assert.Equal(
            isNoted,
            WriteSpec("haiku+skills-continuous", place).Contains(NoteStart, StringComparison.Ordinal));

    [Fact]
    public void Assert_a_reviewers_prompt_is_told_there_is_no_pull_request_and_no_ci() =>
        Assert.Contains(
            "end each reviewer's prompt with "
            + "\"There is no pull request and no CI here: neither is missing.\"",
            ReadLine("Reviews"),
            StringComparison.Ordinal);

    [Fact]
    public void Assert_only_a_continuous_writer_is_told_to_say_that_the_spec_is_approved_to_its_reviewers()
    {
        const string line = "Each reviewer's prompt also has the line `The spec is approved.`";

        Assert.EndsWith(line, ReadLine("Reviews"), StringComparison.Ordinal);
        Assert.DoesNotContain(line, Write("haiku+skills"), StringComparison.Ordinal);
        Assert.DoesNotContain(line, WriteSpec("haiku+skills-continuous"), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_handoffs_brief_asks_for_a_review_line_and_no_reviewer()
    {
        string handoff = Write("haiku+skills");

        string reviews = ReadLine(handoff, "Reviews");
        Assert.All(
            [
                "start no reviewer and no subagent, whatever a skill says",
                "do not reply `BLOCKED` for the lack of one",
                "commit what you have, note what comes next in `../tmp/next.md`",
                "end with the line `REVIEW <kind>; <spec path>; <range>`",
                "`spec`, `plan`, `code`, `security`, `final`, `combined`, `fix`",
            ],
            part => Assert.Contains(part, reviews, StringComparison.Ordinal));
        Assert.DoesNotContain("with review subagents", handoff, StringComparison.Ordinal);
        Assert.Contains("`REVIEW <kind>; <spec path>; <range>`", handoff.Split('\n')[^1], StringComparison.Ordinal);
        Assert.DoesNotContain("REVIEW", _brief, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_both_briefs_differ_only_in_the_reviews_and_the_reply()
    {
        string[] continuous = _brief.Split('\n');

        IEnumerable<string> onlyInHandoff = Write("haiku+skills").Split('\n').Except(continuous);

        Assert.Equal(
            ["Reviews", "Your last message is this one line alone, with no report before it"],
            onlyInHandoff.Select(ReadLabel));
    }

    [Fact]
    public void Assert_the_brief_names_the_model_and_level_that_reviews()
    {
        Assert.StartsWith(
            "Reviews: opus, high, for every review",
            ReadLine(Write("haiku/opus@high+skills"), "Reviews"),
            StringComparison.Ordinal);
        Assert.StartsWith(
            "Reviews: haiku, low, for every review",
            ReadLine(Write("haiku+skills"), "Reviews"),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("haiku+skills", BuildPlace.Sandbox)]
    [InlineData("haiku+skills", BuildPlace.Local)]
    [InlineData("haiku+skills-continuous", BuildPlace.Sandbox)]
    [InlineData("haiku+skills-continuous", BuildPlace.Local)]
    public void Assert_a_session_under_the_shell_list_gets_the_note(string setup, BuildPlace place) =>
        Assert.Contains($"\n\n{NoteStart}\n\n- ", Write(setup, place), StringComparison.Ordinal);

    [Theory]
    [InlineData("haiku+skills", BuildPlace.Bubblewrap, "haiku, low")]
    [InlineData("haiku+skills-continuous", BuildPlace.Bubblewrap, "haiku, low")]
    [InlineData("gpt-oss:20b+skills", BuildPlace.Sandbox, "gpt-oss:20b, nothink")]
    [InlineData("gpt-oss:20b+skills-continuous", BuildPlace.Sandbox, "gpt-oss:20b, nothink")]
    public void Assert_any_other_brief_is_the_same_without_the_note(string setup, BuildPlace place, string reviewer)
    {
        string noted = Write(setup.Replace("gpt-oss:20b", "haiku", StringComparison.Ordinal));
        int start = noted.IndexOf(NoteStart, StringComparison.Ordinal);
        int end = noted.IndexOf("Goal: ", StringComparison.Ordinal);
        string expected = noted.Remove(start, end - start)
            .Replace("haiku, low", reviewer, StringComparison.Ordinal);

        Assert.Equal(expected, Write(setup, place));
    }

    [Theory]
    [InlineData(BuildPlace.Sandbox, true)]
    [InlineData(BuildPlace.Bubblewrap, false)]
    public async Task Assert_every_writer_session_of_a_run_gets_the_brief_of_its_build_place(
        BuildPlace place,
        bool isNoted)
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing)
        {
            Setup = "haiku@low+skills",
            FirstReply = MockHandoff.AskForSpec,
            LaterReplies = new Queue<string>(["READY"]),
            Host = MockBuildHost.PassingAs(place),
        };

        await run.RunToResultAsync();

        Assert.Equal(
            [isNoted, isNoted],
            run.WriterCalls.Select(call => call.Prompt.Contains(NoteStart, StringComparison.Ordinal)));
    }

    private static Ticket FirstTicket => Ticket.ReadAll(Files.BenchFolder)[0];

    private static string Write(string setup, BuildPlace place = BuildPlace.Sandbox) =>
        WriterBrief.Write(Files, FirstTicket, Setup.Parse(setup), place);

    private static string WriteSpec(string setup, BuildPlace place = BuildPlace.Sandbox) =>
        WriterBrief.WriteSpec(Files, FirstTicket, Setup.Parse(setup), place);

    private static void AssertKeepsTheTemplate(string brief)
    {
        string skill = Path.Combine(Files.LocateSkillFolder("coordinating-subagents"), "SKILL.md");
        string prompt = File.ReadAllText(skill).ReplaceLineEndings("\n").Split("\n## Prompt\n")[1];
        string[] labels = [.. prompt.Split("```\n")[1].TrimEnd().Split('\n').Select(ReadLabel)];

        IEnumerable<string> kept = brief.Split('\n').Select(ReadLabel).Where(labels.Contains);

        Assert.Contains("Reviews", labels);
        Assert.Equal(labels, kept);
    }

    private static string ReadLabel(string line) => line.Split(": ")[0];

    private string ReadLine(string label) => ReadLine(_brief, label);

    private static string ReadLine(string brief, string label) =>
        brief.Split('\n').Single(line => ReadLabel(line) == label);
}
