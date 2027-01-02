using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class LadderTests
{
    private const string AlsoWithoutSkills =
        "haiku@low+skills: fails nearly everything with skills, so it also runs without them.";

    private static readonly Setup SkilledHaiku = Setup.Parse("haiku@low+skills");

    [Fact]
    public async Task Assert_a_setup_with_1_of_9_passed_climbs_again_with_a_self_review()
    {
        AddSkilledTierOne();

        MockSessions sessions = MockFailing([.. Enumerable.Range(0, 8)]);

        bool isDone = await CreateSetupRuns(sessions).ClimbAsync([SkilledHaiku], ReadTickets(), Ladder.RunsPerTicket);

        Assert.False(isDone);
        Assert.Contains(AlsoWithoutSkills, _output.ToString(), StringComparison.Ordinal);
        Assert.Equal(9, _store.ReadAll().Count(run => run.Setup == "haiku@low,haiku@low"));
        Assert.Contains("haiku@low,haiku@low: Halted at tier 2", _output.ToString(), StringComparison.Ordinal);
        SessionRequest[] unskilled = [.. sessions.Requests.Skip(9).Take(2)];
        Assert.Equal([Role.Writer, Role.Reviewer], unskilled.Select(request => request.Role));
        Assert.All(unskilled, request => Assert.Equal(SkilledHaiku.Writer, request.Model));
        Assert.Equal("", unskilled[1].ResumeId);
    }

    [Fact]
    public async Task Assert_a_setup_with_2_of_9_passed_does_not()
    {
        AddSkilledTierOne();

        await CreateSetupRuns(MockFailing([.. Enumerable.Range(0, 7)])).ClimbAsync(
            [SkilledHaiku], ReadTickets(), Ladder.RunsPerTicket);

        Assert.Equal(9, _store.ReadAll().Count);
        Assert.DoesNotContain("fails nearly everything", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_an_interrupted_climb_has_no_fallback()
    {
        AddSkilledTierOne();
        int calls = 0;
        MockSessions sessions = new MockSessions(_ =>
            MockSessions.ReadFixture(calls++ < 2 ? "turn-cap.jsonl" : "not-logged-in.jsonl"));

        await CreateSetupRuns(sessions).ClimbAsync([SkilledHaiku], ReadTickets(), Ladder.RunsPerTicket);

        Assert.Equal(["haiku@low+skills", "haiku@low+skills"], _store.ReadAll().Select(run => run.Setup));
        Assert.DoesNotContain("fails nearly everything", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_named_ticket_call_has_no_fallback()
    {
        AddSkilledTierOne();

        await CreateSetupRuns(MockFailing([.. Enumerable.Range(0, 9)]))
            .RunNamedAsync([SkilledHaiku], [.. ReadTickets().Where(ticket => ticket.Tier == 1)], repeats: 3);

        Assert.All(_store.ReadAll(), run => Assert.Equal("haiku@low+skills", run.Setup));
        Assert.DoesNotContain("fails nearly everything", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_local_writer_with_a_reviewer_outside_claude_code_gets_no_fallback_and_says_why()
    {
        AddSkilledTierOne();
        Setup setup = Setup.Parse("gpt-oss:20b/opus+skills~opencode");

        await CreateSetupRuns(MockFailing([.. Enumerable.Range(0, 18)])).ClimbAsync(
            [setup], ReadTickets(), Ladder.RunsPerTicket);

        Assert.All(_store.ReadAll(), run => Assert.Equal(setup.FolderName, run.Setup));
        Assert.Contains(
            $"{setup.FolderName}: fails nearly everything with skills, and is not run without them. Not built yet",
            _output.ToString(),
            StringComparison.Ordinal);
    }

    private void AddSkilledTierOne()
    {
        MockSkills.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
        foreach (string ticket in (string[])["1-1-late-fee", "1-2-search", "1-3-return"])
        {
            MockSkills.AddSkilledTicket(_repository, ticket);
        }
    }
}
