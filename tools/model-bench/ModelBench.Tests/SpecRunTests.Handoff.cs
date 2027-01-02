using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockHandoff;

namespace ModelBench.Tests;

public sealed partial class SpecRunTests
{
    private const string Handoff = "haiku@low+skills";

    private const string AskForSpecReview = $"REVIEW spec; {SpecName}; none";

    private const string AskForFixReview = $"REVIEW fix; {SpecName}; HEAD~1..HEAD";

    private const string TicketLine = $"The spec was written from the ticket in {TicketName}.";

    private const string PlanLine = "The spec leaves out Plan on purpose.";

    [Theory]
    [InlineData(Handoff, "haiku", "low")]
    [InlineData("haiku@low/sonnet@high+skills", "sonnet", "high")]
    public async Task Assert_a_spec_run_works_by_handoff_with_the_same_model_or_a_separate_reviewer(
        string setup,
        string reviewer,
        string level)
    {
        AnswerByHandoff([MockReviewedRun.FindsFault], AskForSpecReview, "READY");

        SpecResult result = Assert.IsType<SpecStored>(await RunAsync(setup)).Result;

        Assert.Equal([Role.Writer, Role.Reviewer, Role.Writer], _requests.Select(request => request.Role));
        Assert.Equal(new ModelChoice(reviewer, level), _requests[1].Model);
        Assert.StartsWith(_requests[0].Prompt.TrimEnd(), _requests[2].Prompt, StringComparison.Ordinal);
        Assert.Contains(MockReviewedRun.FindsFault, _requests[2].Prompt, StringComparison.Ordinal);
        Assert.Equal(FailReason.None, result.Reason);
        Assert.Equal(new Ready(), result.Reply);
        Assert.Equal(["spec"], result.ReviewKinds);
        Assert.Equal(Setup.Parse(setup).FolderName, result.Setup);
    }

    [Fact]
    public async Task Assert_the_spec_reviewers_prompt_names_the_ticket_and_the_left_out_plan()
    {
        List<bool> isTicketThere = [];
        _write = copy => isTicketThere.Add(File.Exists(Path.Combine(copy, TicketName)));
        AnswerByHandoff(
            [MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing],
            AskForSpecReview,
            AskForFixReview,
            "READY");

        await RunAsync(Handoff);

        string[] prompts =
            [.. _requests.Where(request => request.Role == Role.Reviewer).Select(request => request.Prompt)];
        Assert.Equal(
            $"Read .claude/skills/review-pass/SKILL.md and follow it. Kind: spec. Spec: {SpecName}.\n\n"
            + $"{TicketLine}\n\n{PlanLine}\n\n{WriterBrief.NothingMissing}",
            prompts[0]);
        Assert.Contains($"Kind: fix. Spec: {SpecName}.", prompts[1], StringComparison.Ordinal);
        Assert.Contains($"\n\n{TicketLine}\n\n{PlanLine}\n\n", prompts[1], StringComparison.Ordinal);
        Assert.All(isTicketThere, Assert.True);
    }

    [Fact]
    public async Task Assert_a_reviewer_of_a_writing_run_gets_no_ticket_or_plan_line()
    {
        using MockReviewedRun run =
            CreateHandoff(Handoff, [AskForSpec, "READY"], MockReviewedRun.FindsNothing);

        await run.RunToResultAsync();

        string prompt = Assert.Single(run.ReviewerCalls).Prompt;
        Assert.DoesNotContain("written from the ticket", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain(PlanLine, prompt, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, new[] { MockReviewedRun.FindsNothing }, new[] { AskForSpecReview, "READY" })]
    [InlineData(false, new[] { MockReviewedRun.FindsFault }, new[] { AskForSpecReview, "READY" })]
    [InlineData(
        true,
        new[] { MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing },
        new[] { AskForSpecReview, AskForFixReview, "READY" })]
    [InlineData(
        true,
        new[]
        {
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsFault,
            MockReviewedRun.FindsFault,
        },
        new[]
        {
            AskForSpecReview,
            AskForFixReview,
            AskForFixReview,
            AskForFixReview,
            AskForFixReview,
            "BLOCKED the review is not clean",
        })]
    [InlineData(false, new string[0], new[] { "READY" })]
    public async Task Assert_a_spec_run_records_whether_its_spec_review_finished(
        bool isFinished,
        string[] reviews,
        string[] writerReplies)
    {
        AnswerByHandoff(reviews, writerReplies);

        SpecResult result = Assert.IsType<SpecStored>(await RunAsync(Handoff)).Result;

        Assert.Equal(isFinished, result.HasFinishedSpecReview);
        Assert.True(ResultStore.TryReadSpec(FolderOf(Handoff), out SpecResult? stored));
        Assert.Equal(isFinished, stored.HasFinishedSpecReview);
        Assert.Equal(result.ReviewKinds, stored.ReviewKinds);
        Assert.Equal(reviews.Length, result.ReviewKinds.Count);
    }

    [Fact]
    public async Task Assert_a_continuous_spec_run_records_the_reviews_of_its_subagents()
    {
        object[] call = MockReviewedRun.CreateSubagentCall(
            "subagent-1",
            $"Read .claude/skills/review-pass/SKILL.md and follow it. Kind: spec. Spec: {SpecName}.",
            MockReviewedRun.FindsNothing);
        _answer = request =>
        {
            Finished finished = MockReviewedRun.Finish("spec-session", request.ExactModel, "READY");
            return finished with
            {
                Output = string.Join('\n', call.Select(entry => JsonSerializer.Serialize(entry))
                    .Append(finished.Output)),
            };
        };

        SpecResult result = await RunToResultAsync();

        Assert.Equal(["spec"], result.ReviewKinds);
        Assert.True(result.HasFinishedSpecReview);
    }

    [Fact]
    public async Task Assert_a_spec_reviewer_that_reaches_a_cap_fails_the_spec_run()
    {
        _answer = request => request.Role == Role.Reviewer
            ? MockSessions.ReadFixture("turn-cap.jsonl")
            : MockReviewedRun.Finish("spec-session", request.ExactModel, AskForSpecReview);

        SpecResult result = Assert.IsType<SpecStored>(await RunAsync(Handoff)).Result;

        Assert.Equal(FailReason.TurnCap, result.Reason);
        Assert.False(result.HasFinishedSpecReview);
    }

    private string FolderOf(string setup) =>
        Store.SpecRunFolder(Ticket.Name, Setup.Parse(setup), repeat: 1, BuildPlace.Local);

    private void AnswerByHandoff(string[] reviews, params string[] writerReplies)
    {
        Queue<string> found = new Queue<string>(reviews);
        Queue<string> replies = new Queue<string>(writerReplies);
        _answer = request => MockReviewedRun.Finish(
            $"spec-session-{_requests.Count}",
            request.ExactModel,
            request.Role == Role.Reviewer ? found.Dequeue() : replies.Dequeue());
    }
}
