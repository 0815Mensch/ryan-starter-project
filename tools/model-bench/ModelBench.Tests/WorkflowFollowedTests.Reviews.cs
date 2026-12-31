using System.Text.Json;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class WorkflowFollowedTests
{
    [Theory]
    [InlineData(SmallLines)]
    [InlineData(LargerLines)]
    public void Assert_a_code_review_without_security_is_not_followed(int codeLines)
    {
        string diff = Spec + WriteAddedFileDiff(CodeFile, codeLines);

        Assert.False(IsFollowed(new Ready(), diff, "spec plan code final"));
        Assert.False(IsFollowed(new Ready(), diff, "spec plan security final"));
        Assert.True(IsFollowed(new Ready(), diff, "spec plan code security final"));
    }

    [Fact]
    public void Assert_a_larger_change_needs_two_combined_reviews_without_code()
    {
        Assert.False(IsFollowed(new Ready(), Spec + LargeCode, "spec plan combined final"));
        Assert.True(IsFollowed(new Ready(), Spec + LargeCode, "spec plan combined combined final"));
    }

    [Theory]
    [InlineData("spec! combined", SmallLines)]
    [InlineData("spec combined!", SmallLines)]
    [InlineData("spec combined?", SmallLines)]
    [InlineData("spec combined combined!", SmallLines)]
    [InlineData("spec combined fix!", SmallLines)]
    [InlineData("spec plan! code security final", LargerLines)]
    [InlineData("spec plan code! security final", LargerLines)]
    [InlineData("spec plan code fix security! final", LargerLines)]
    [InlineData("spec plan code security final!", LargerLines)]
    [InlineData("spec plan combined! combined final", LargerLines)]
    public void Assert_a_review_left_not_clean_is_not_followed(string kinds, int codeLines)
    {
        string diff = Spec + WriteAddedFileDiff(CodeFile, codeLines);

        Assert.False(IsFollowed(new Ready(), diff, kinds));
        Assert.True(IsFollowed(new Ready(), diff, kinds.Replace("!", "").Replace("?", "")));
    }

    [Theory]
    [InlineData("spec! fix combined")]
    [InlineData("spec! fix! fix combined")]
    [InlineData("spec combined! fix")]
    [InlineData("spec plan code! security! fix final")]
    [InlineData("spec plan code! fix security final")]
    public void Assert_a_clean_fix_pass_finishes_a_review(string kinds)
    {
        Assert.True(IsFollowed(new Ready(), Spec + SmallCode, kinds));
    }

    [Theory]
    [InlineData("spec combined! fix! fix! fix!", false)]
    [InlineData("spec combined! fix! fix! fix! fix!", true)]
    [InlineData("spec plan code! security! fix! fix! final", false)]
    [InlineData("spec plan code! security! fix! fix! fix! final", true)]
    public void Assert_a_review_at_5_passes_is_finished(string kinds, bool expected)
    {
        Assert.Equal(expected, IsFollowed(new Ready(), Spec + SmallCode, kinds));
    }

    [Theory]
    [InlineData("spec! fix! fix! fix! fix!", LargerLines, true)]
    [InlineData("spec plan! fix! fix! fix! fix!", LargerLines, true)]
    [InlineData("spec combined! fix! fix! fix! fix!", SmallLines, true)]
    [InlineData("spec plan combined! fix! fix! fix! fix!", LargerLines, true)]
    [InlineData("spec plan code! security! fix! fix! fix!", LargerLines, true)]
    [InlineData("spec plan code security final! fix! fix! fix! fix!", LargerLines, true)]
    [InlineData("spec! fix! fix! fix!", LargerLines, false)]
    [InlineData("spec combined! fix! fix! fix! fix!", LargerLines, false)]
    [InlineData("plan! fix! fix! fix! fix!", LargerLines, false)]
    [InlineData("spec code! fix! fix! fix! fix!", LargerLines, false)]
    [InlineData("spec! combined! fix! fix! fix! fix!", SmallLines, false)]
    public void Assert_a_run_blocked_at_the_limit_followed(string kinds, int codeLines, bool expected)
    {
        string diff = Spec + WriteAddedFileDiff(CodeFile, codeLines);

        Assert.Equal(expected, IsFollowed(new Blocked("the review limit"), diff, kinds));
    }

    [Fact]
    public void Assert_each_pass_of_a_run_has_its_verdict_in_the_transcript()
    {
        object[] calls = [CreateCall("a", "spec"), CreateCall("b", "code"), CreateCall("c", "final")];
        object[] said =
        [
            new { type = "tool_use", name = "SubagentHandback", input = new { message = "Verdict: Not clean" } },
            new { type = "tool_use", name = "Write", input = new { content = "Verdict: Clean" } },
        ];
        object[] text = [new { type = "text", text = "Findings: none.\nVerdict: Clean\nagentId: 1" }];
        object[] results =
        [
            new { type = "tool_result", tool_use_id = "a", content = "Verdict: Clean" },
            new { type = "tool_result", tool_use_id = "b", content = "Handed back." },
            new { type = "tool_result", tool_use_id = "c", content = text },
        ];
        string output = string.Join(
            '\n',
            JsonSerializer.Serialize(new { type = "assistant", message = new { content = calls } }),
            JsonSerializer.Serialize(
                new { type = "assistant", parent_tool_use_id = "b", message = new { content = said } }),
            JsonSerializer.Serialize(new { type = "user", message = new { content = results } }));

        Assert.Equal(
            [
                new ReviewPass("spec", ReviewVerdict.Clean),
                new ReviewPass("code", ReviewVerdict.NotClean),
                new ReviewPass("final", ReviewVerdict.Clean),
            ],
            Transcript.Read(output).Reviews);
    }

    [Theory]
    [InlineData(ProxyFixture.Messages, false)]
    [InlineData(ProxyFixture.Messages, true)]
    [InlineData(ProxyFixture.Responses, false)]
    [InlineData(ProxyFixture.Responses, true)]
    public async Task Assert_each_pass_of_a_run_has_its_verdict_at_the_proxy(string api, bool stream)
    {
        await using ProxyFixture proxy = await ProxyFixture.StartAsync(
            new TextAnswer("Looked.\nVerdict: Not clean"),
            new TextAnswer("The shelf is mended."));
        object[] history = AskForCodeReview();
        string review = api == ProxyFixture.Messages
            ? WriteRequestBody(new { messages = history, stream })
            : WriteRequestBody(new { input = history, stream });

        await proxy.PostAsync(api, review);
        await proxy.PostAsync(api, review);

        Assert.Equal([new ReviewPass("code", ReviewVerdict.NotClean)], proxy.Proxy.Reviews);
    }

    [Theory]
    [InlineData(MockReviewedRun.FindsNothing, "Clean", true)]
    [InlineData(MockReviewedRun.FindsFault, "NotClean", false)]
    [InlineData($"{MockReviewedRun.FindsNothing}\n\nHope this helps.", "Clean", true)]
    public async Task Assert_each_pass_of_a_handoff_run_has_the_verdict_of_its_reviewer(
        string review,
        string verdict,
        bool isFollowed)
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing, review)
        {
            Setup = Handoff,
            FirstReply = MockHandoff.AskForSpec,
            LaterReplies = new Queue<string>([$"REVIEW combined; {MockHandoff.SpecFile}; origin/main..HEAD", "READY"]),
            Write = request =>
            {
                string folder = Directory.CreateDirectory(Path.Combine(request.Folder, "specs/fee")).FullName;
                File.WriteAllText(Path.Combine(folder, "spec.md"), "# Fee\n");
            },
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["Clean", verdict], result.ReviewVerdicts);
        Assert.Equal(isFollowed, result.WorkflowFollowed);
    }

    private static object CreateCall(string id, string kind) =>
        new { type = "tool_use", id, name = "Agent", input = new { prompt = $"{AskForReview} Kind: {kind}." } };
}
