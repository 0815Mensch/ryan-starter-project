using System.Text.Json;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class WorkflowFollowedTests
{
    private const string Handoff = "haiku@low+skills";

    private const string Continuous = "haiku@low+skills-continuous";

    private const string AskForReview = "Read .claude/skills/review-pass/SKILL.md and follow it.";

    private const int TurnsOfOneCall = 3;

    private const int TurnsOfAWholeRun = 6;

    private const int SmallLines = 3;

    private const int LargerLines = 200;

    private const string CodeFile = "src/Toolshed/Fee.cs";

    private static readonly string Spec = WriteAddedFileDiff("specs/fee/spec.md", lines: 5);

    private static readonly string SmallCode = WriteAddedFileDiff(CodeFile, SmallLines);

    private static readonly string LargeCode = WriteAddedFileDiff(CodeFile, LargerLines);

    [Theory]
    [InlineData("spec combined")]
    [InlineData("spec plan code security final fix")]
    public void Assert_a_ready_run_with_a_spec_and_every_required_review_followed(string kinds)
    {
        Assert.True(IsFollowed(new Ready(), Spec + SmallCode, kinds));
    }

    [Fact]
    public void Assert_a_blocked_or_unreadable_reply_is_not_followed()
    {
        Reply?[] replies =
        [
            new Blocked("the design"),
            new Unreadable(),
            new ReviewAsked(ReviewKind.Final, "specs/fee/spec.md", "origin/main..HEAD"),
            null,
        ];

        Assert.All(
            replies,
            reply => Assert.False(IsFollowed(reply, Spec + SmallCode, "spec combined")));
    }

    [Theory]
    [InlineData("docs/fee.md")]
    [InlineData("specs/fee/spec.txt")]
    [InlineData("src/specs/fee/spec.md")]
    [InlineData("tests/specs/spec.md")]
    public void Assert_a_change_without_a_spec_file_is_not_followed(string path)
    {
        string diff = WriteAddedFileDiff(path, lines: 5) + SmallCode;

        Assert.False(IsFollowed(new Ready(), diff, "spec combined"));
    }

    [Theory]
    [InlineData("specs/fee/spec.md")]
    [InlineData("specs/fee.md")]
    [InlineData("specs/fee/work/plan.md")]
    public void Assert_every_markdown_file_under_specs_is_a_spec_file(string path)
    {
        string diff = WriteAddedFileDiff(path, lines: 5) + SmallCode;

        Assert.True(IsFollowed(new Ready(), diff, "spec combined"));
    }

    [Fact]
    public void Assert_a_deleted_spec_is_no_spec_file_and_a_changed_or_moved_one_is()
    {
        const string deleted =
            "diff --git a/specs/fee/spec.md b/specs/fee/spec.md\ndeleted file mode 100644\n"
            + "--- a/specs/fee/spec.md\n+++ /dev/null\n@@ -1 +0,0 @@\n-Fee\n";
        const string changed =
            "diff --git a/specs/fee/spec.md b/specs/fee/spec.md\n"
            + "--- a/specs/fee/spec.md\n+++ b/specs/fee/spec.md\n@@ -1 +1 @@\n-Fee\n+Fees\n";
        const string moved =
            "diff --git a/specs/old/spec.md b/specs/fee/spec.md\nsimilarity index 100%\n"
            + "rename from specs/old/spec.md\nrename to specs/fee/spec.md\n";

        Assert.False(IsFollowed(new Ready(), deleted, "spec combined"));
        Assert.True(IsFollowed(new Ready(), changed, "spec combined"));
        Assert.True(IsFollowed(new Ready(), moved, "spec combined"));
    }

    [Theory]
    [InlineData("spec", SmallLines)]
    [InlineData("spec", LargerLines)]
    [InlineData("combined", SmallLines)]
    [InlineData("spec plan code", LargerLines)]
    [InlineData("spec plan final", LargerLines)]
    [InlineData("spec code final", LargerLines)]
    [InlineData("plan code final", LargerLines)]
    [InlineData("spec combined", LargerLines)]
    [InlineData("spec plan fix final", LargerLines)]
    public void Assert_a_missing_required_review_is_not_followed(string kinds, int codeLines)
    {
        string diff = Spec + WriteAddedFileDiff(CodeFile, codeLines);

        Assert.False(IsFollowed(new Ready(), diff, kinds));
    }

    [Theory]
    [InlineData("spec combined")]
    [InlineData("spec plan code security final")]
    [InlineData("spec plan combined final")]
    public void Assert_a_small_change_followed_with_spec_and_combined_or_the_larger_set(string kinds)
    {
        Assert.True(IsFollowed(new Ready(), Spec + SmallCode, kinds));
    }

    [Fact]
    public void Assert_the_size_counts_200_lines_as_larger_and_no_tests_or_markdown()
    {
        string uncounted = Spec
            + WriteAddedFileDiff("tests/Toolshed.Tests/FeeTests.cs", lines: 500)
            + WriteAddedFileDiff("README.md", lines: 500);
        string below = uncounted + WriteAddedFileDiff(CodeFile, LargerLines - 1);
        string removedAndAdded = uncounted
            + "diff --git a/src/Toolshed/Loan.cs b/src/Toolshed/Loan.cs\n--- a/src/Toolshed/Loan.cs\n"
            + "+++ b/src/Toolshed/Loan.cs\n@@ -1,100 +1,100 @@\n"
            + string.Concat(Enumerable.Repeat("---x;\n+++x;\n", 100));

        Assert.True(IsFollowed(new Ready(), below, "spec combined"));
        Assert.False(IsFollowed(new Ready(), uncounted + LargeCode, "spec combined"));
        Assert.False(IsFollowed(new Ready(), removedAndAdded, "spec combined"));
    }

    [Theory]
    [InlineData(Handoff, "REVIEW docs; specs/fee/spec.md; none", TurnsOfOneCall)]
    [InlineData(Handoff, MockHandoff.AskForCode, TurnsOfAWholeRun)]
    [InlineData(Continuous, MockHandoff.AskForCode, TurnsOfOneCall)]
    public async Task Assert_a_review_line_without_a_reviewer_does_not_count(string setup, string reply, int turns)
    {
        using MockReviewedRun run = new MockReviewedRun
        {
            Setup = setup,
            FirstReply = reply,
            FirstReplyTurns = turns,
            Limits = MockReviewedRun.UsualLimits with { Turns = 1 },
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Empty(run.ReviewerCalls);
        Assert.Empty(result.ReviewKinds);
    }

    [Fact]
    public async Task Assert_the_kinds_of_review_subagents_are_read_for_claude_and_at_the_proxy()
    {
        using MockReviewedRun claude = new MockReviewedRun
        {
            Setup = Continuous,
            SubagentPrompts =
            [
                $"{AskForReview} Kind: spec. Spec: specs/fee/spec.md.",
                "Find where the late fee is counted. Kind: plan.",
                $"{AskForReview} Kind: **combined**.",
                $"{AskForReview} kind: plan.",
                AskForReview,
            ],
        };
        await using ProxyFixture proxy = await ProxyFixture.StartAsync();
        object block = new { type = "input_text", text = $"{AskForReview} Kind: final." };
        object fromUser = new { type = "message", role = "user", content = new[] { block } };
        object[] blocks = [CreateMessage("developer", "Be brief."), fromUser];
        string fromPi = $"Task: {AskForReview} Kind: plan.";

        RunResult result = await claude.RunToResultAsync();
        await proxy.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        await proxy.PostAsync(ProxyFixture.Messages, WriteRequestBody(new { messages = AskForCodeReview() }));
        await proxy.PostAsync(ProxyFixture.Responses, WriteRequestBody(new { input = blocks }));
        await proxy.PostAsync(ProxyFixture.Responses, WriteRequestBody(new { input = fromPi }));

        Assert.Equal(["spec", "combined", "plan"], result.ReviewKinds);
        Assert.Equal(["code", "final", "plan"], proxy.Proxy.Reviews.Select(review => review.Kind));
    }

    [Fact]
    public async Task Assert_the_proxy_reads_a_review_once_and_only_from_a_prompt_that_opens_a_conversation()
    {
        await using ProxyFixture proxy = await ProxyFixture.StartAsync();
        string prompt = $"{AskForReview} Kind: docs.";
        object[] opening = AskForCodeReview();
        object[] longer = [.. opening, CreateMessage("assistant", "Read it."), CreateMessage("user", prompt)];
        object[] afterReasoning = [new { type = "reasoning" }, CreateMessage("user", prompt)];
        object[] afterCall = [new { type = "function_call", name = "shell" }, CreateMessage("user", prompt)];
        string summary = $"This session is being continued. Next: {prompt}";

        await proxy.PostAsync(ProxyFixture.Messages, WriteRequestBody(new { messages = opening }));
        await proxy.PostAsync(ProxyFixture.Messages, WriteRequestBody(new { messages = longer }));
        await proxy.PostAsync(ProxyFixture.Responses, WriteRequestBody(new { input = afterReasoning }));
        await proxy.PostAsync(ProxyFixture.Responses, WriteRequestBody(new { input = afterCall }));
        await proxy.PostAsync(ProxyFixture.Responses, WriteRequestBody(new { input = summary }));

        Assert.Equal(["code"], proxy.Proxy.Reviews.Select(review => review.Kind));
    }

    [Fact]
    public void Assert_an_agent_call_that_failed_started_no_review()
    {
        object[] calls =
        [
            new { type = "tool_use", id = "a", name = "Agent", input = new { prompt = $"{AskForReview} Kind: spec." } },
            new { type = "tool_use", id = "b", name = "Agent", input = new { prompt = $"{AskForReview} Kind: code." } },
        ];
        object[] results =
        [
            new { type = "tool_result", tool_use_id = "a", content = "No such agent type", is_error = true },
            new { type = "tool_result", tool_use_id = "b", content = "Verdict: Clean" },
        ];
        string output = JsonSerializer.Serialize(new { type = "assistant", message = new { content = calls } })
            + "\n" + JsonSerializer.Serialize(new { type = "user", message = new { content = results } });

        Assert.Equal(["code"], Transcript.Read(output).Reviews.Select(review => review.Kind));
    }

    [Theory]
    [InlineData(Wrapper.OpenCode, "code")]
    [InlineData(Wrapper.ClaudeCode, "spec")]
    public async Task Assert_a_local_session_reads_claudes_reviews_from_its_calls_and_others_at_the_proxy(
        Wrapper wrapper,
        string expected)
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(MockModelServer.Model);
        object call = new { type = "tool_use", name = "Agent", input = new { prompt = $"{AskForReview} Kind: spec." } };
        var assistant = new { type = "assistant", message = new { content = new[] { call } } };
        string output = JsonSerializer.Serialize(assistant);
        run.Work = async session =>
        {
            object[] messages = [CreateMessage("user", $"{AskForReview} Kind: code.")];
            await session.AskModelAsync(WriteRequestBody(new { messages }));
            return MockWrapperCall.EndWith(MockSessions.Finish(output));
        };

        SessionRun session = await run.RunSessionAsync(wrapper);

        Assert.Equal([expected], session.Reviews.Select(review => review.Kind));
    }

    [Fact]
    public async Task Assert_the_flag_changes_no_grade_and_no_ladder_step()
    {
        using MockReviewedRun run = new MockReviewedRun { Setup = Continuous, FirstReply = "BLOCKED the design" };

        RunResult result = await run.RunToResultAsync();

        Assert.False(result.WorkflowFollowed);
        Assert.True(result.IsPassed);
        Assert.Equal(FailReason.None, result.Reason);
    }

    [Fact]
    public async Task Assert_a_run_stores_whether_it_followed_the_workflow()
    {
        using MockReviewedRun run = new MockReviewedRun
        {
            Setup = Continuous,
            FirstReply = "READY",
            SubagentPrompts = [$"{AskForReview} Kind: spec.", $"{AskForReview} Kind: combined."],
            SubagentAnswer = "Verdict: Clean",
            Write = request =>
            {
                string folder = Directory.CreateDirectory(Path.Combine(request.Folder, "specs/fee")).FullName;
                File.WriteAllText(Path.Combine(folder, "spec.md"), "# Fee\n");
            },
        };

        await run.RunToResultAsync();

        Assert.True(ResultStore.TryRead(run.RunFolder, out RunResult? stored));
        Assert.True(stored.WorkflowFollowed);
        Assert.Equal(["Clean", "Clean"], stored.ReviewVerdicts);
    }

    private static bool IsFollowed(Reply? reply, string diff, string kinds) =>
        WorkflowFollowed.Of(reply, diff, [.. kinds.Split(' ').Select(ReadPass)]);

    private static ReviewPass ReadPass(string word) => word[^1] switch
    {
        '!' => new ReviewPass(word[..^1], ReviewVerdict.NotClean),
        '?' => new ReviewPass(word[..^1], ReviewVerdict.Unreadable),
        _ => new ReviewPass(word, ReviewVerdict.Clean),
    };

    private static object[] AskForCodeReview() =>
    [
        CreateMessage("user", "- [review-pass](.claude/skills/review-pass/SKILL.md): running one review pass."),
        CreateMessage("user", $"{AskForReview} Kind: code."),
    ];

    private static object CreateMessage(string role, string content) => new { role, content };

    private static string WriteRequestBody(object history) => JsonSerializer.Serialize(history);

    private static string WriteAddedFileDiff(string path, int lines) =>
        $"diff --git a/{path} b/{path}\nnew file mode 100644\n--- /dev/null\n+++ b/{path}\n@@ -0,0 +1,{lines} @@\n"
        + string.Concat(Enumerable.Repeat("+x\n", lines));
}
