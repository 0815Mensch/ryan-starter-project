using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ScreenTests
{
    private static readonly StageCall OneSetup =
        new StageCall([Wrapper.ClaudeCode], [ModelChoice.Parse("gpt-oss:20b")]);

    [Fact]
    public async Task Assert_a_screen_setup_with_no_passed_run_also_runs_each_ticket_without_skills()
    {
        MockSessions sessions = FailingWithSkills();

        await RunStageAsync(sessions, OneSetup);

        SessionRequest[] reviews =
            [.. sessions.Requests.Where(request => request is { Role: Role.Reviewer, Skills: SkillSet.None })];
        Assert.Equal(ScreenTickets.Names.Count, reviews.Length);
        Assert.All(reviews, request => Assert.Equal((OneSetup.Models[0], ""), (request.Model, request.ResumeId)));
        string[] expected =
        [
            .. ScreenTickets.Names.Select(ticket => $"gpt-oss=20b@nothink,gpt-oss=20b@nothink {ticket}"),
            .. ScreenTickets.Names.Select(ticket => $"gpt-oss=20b@nothink+skills {ticket}"),
        ];
        Assert.Equal(
            expected.Order(StringComparer.Ordinal),
            new ResultStore(ResultsFolder).ReadAll()
                .Select(result => $"{result.Setup} {result.Ticket}")
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Assert_a_screen_setup_with_one_passed_run_runs_nothing_without_skills()
    {
        int calls = 0;
        MockSessions sessions = new MockSessions(_ => calls++ == 0
            ? MockSessions.ReadFixture("session.jsonl")
            : MockSessions.ReadFixture("turn-cap.jsonl"));

        await RunStageAsync(sessions, OneSetup);

        Assert.Single(new ResultStore(ResultsFolder).ReadAll(), result => result.IsPassed);
        AssertNoRunWithoutSkills(sessions);
    }

    [Fact]
    public async Task Assert_a_passed_run_that_did_not_follow_keeps_the_screen_fallback_away()
    {
        await RunStageAsync(_sessions, OneSetup);

        Assert.All(new ResultStore(ResultsFolder).ReadAll(), result => Assert.False(result.WorkflowFollowed));
        AssertNoRunWithoutSkills(_sessions);
    }

    [Fact]
    public async Task Assert_a_screen_setup_with_a_missing_run_has_no_fallback_yet()
    {
        int calls = 0;
        MockSessions sessions = new MockSessions(request => calls++ < TriesOfOneRun
            ? MockOutsideRead.GotThrough(request, MockSessions.ReadFixture("session.jsonl"))
            : MockSessions.ReadFixture("turn-cap.jsonl"));

        StageReportResult report = await RunStageAsync(sessions, OneSetup);

        Assert.False(report.HasEveryRun);
        AssertNoRunWithoutSkills(sessions);
        Assert.DoesNotContain("## Without skills", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_screen_report_shows_the_runs_without_skills_apart()
    {
        MockSessions sessions = new MockSessions(request =>
            request.Wrapper == Wrapper.ClaudeCode && request.Skills != SkillSet.None
                ? MockSessions.ReadFixture("turn-cap.jsonl")
                : MockSessions.ReadFixture("session.jsonl"));

        StageReportResult report = await RunStageAsync(sessions, new StageCall(Wrappers, [Models[0]]));

        Assert.True(report.HasEveryRun);
        string apart = report.Markdown.Split("## Without skills\n\n")[1].Split("\n\nTurns are requests")[0];
        Assert.StartsWith(
            "Each of these failed nearly everything with skills. These runs count in no order.",
            apart,
            StringComparison.Ordinal);
        Assert.Contains("| claude | gpt-oss:20b@nothink | 4 of 4 | 0 |", apart, StringComparison.Ordinal);
        Assert.DoesNotContain("opencode", apart, StringComparison.Ordinal);
        Assert.Contains("| claude | gpt-oss:20b@nothink | 0 of 4 | 0 |", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_screen_fallback_that_cannot_resume_its_writer_is_not_run_and_the_report_says_why()
    {
        MockSessions sessions = FailingWithSkills();

        StageReportResult report =
            await RunStageAsync(sessions, new StageCall([Wrapper.OpenCode], [OneSetup.Models[0]]));

        AssertNoRunWithoutSkills(sessions);
        Assert.True(report.HasEveryRun);
        Assert.DoesNotContain("## Without skills", report.Markdown, StringComparison.Ordinal);
        Assert.Contains(
            "## Not run without skills\n\n- gpt-oss=20b@nothink+skills~opencode: fails nearly everything with "
                + "skills, and is not run without them. Not built yet",
            report.Markdown,
            StringComparison.Ordinal);
    }

    private static MockSessions FailingWithSkills() => new MockSessions(request => request.Skills == SkillSet.None
        ? MockSessions.ReadFixture("session.jsonl")
        : MockSessions.ReadFixture("turn-cap.jsonl"));

    private static void AssertNoRunWithoutSkills(MockSessions sessions) =>
        Assert.DoesNotContain(sessions.Requests, request => request.Skills == SkillSet.None);
}
