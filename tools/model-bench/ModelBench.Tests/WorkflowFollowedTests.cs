using System.Text.Json;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class WorkflowFollowedTests
{
    private const string Handoff = "haiku@low+skills";

    private const string Continuous = "haiku@low+skills-continuous";

    private const string ReviewPass = "Read .claude/skills/review-pass/SKILL.md and follow it.";

    private const int TurnsOfOneCall = 3;

    private const int TurnsOfAWholeRun = 6;

    private static readonly string Spec = AddFile("specs/fee/spec.md", lines: 5);

    private static readonly string SmallCode = AddFile("src/Toolshed/Fee.cs", lines: 3);

    private static readonly string LargeCode = AddFile("src/Toolshed/Fee.cs", lines: 200);

    [Theory]
    [InlineData("spec combined")]
    [InlineData("spec plan code security final fix")]
    public void Assert_a_ready_run_with_a_spec_and_every_required_review_followed(string kinds)
    {
        Assert.True(WorkflowFollowed.Of(new Ready(), Spec + SmallCode, kinds.Split(' ')));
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
            reply => Assert.False(WorkflowFollowed.Of(reply, Spec + SmallCode, ["spec", "combined"])));
    }

    [Theory]
    [InlineData("specs/fee/work/plan.md")]
    [InlineData("specs/fee/work/spec.md")]
    [InlineData("src/specs/fee/spec.md")]
    [InlineData("specs/fee/notes.md")]
    [InlineData("tests/specs/spec.md")]
    public void Assert_a_change_without_a_spec_file_is_not_followed(string path)
    {
        Assert.False(WorkflowFollowed.Of(new Ready(), AddFile(path, lines: 5) + SmallCode, ["spec", "combined"]));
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

        Assert.False(WorkflowFollowed.Of(new Ready(), deleted, ["spec", "combined"]));
        Assert.True(WorkflowFollowed.Of(new Ready(), changed, ["spec", "combined"]));
        Assert.True(WorkflowFollowed.Of(new Ready(), moved, ["spec", "combined"]));
    }

    [Theory]
    [InlineData("spec", false)]
    [InlineData("spec", true)]
    [InlineData("combined", false)]
    [InlineData("spec plan code", true)]
    [InlineData("spec plan final", true)]
    [InlineData("spec code final", true)]
    [InlineData("plan code final", true)]
    [InlineData("spec combined", true)]
    [InlineData("spec plan fix final", true)]
    public void Assert_a_missing_required_review_is_not_followed(string kinds, bool isLarger)
    {
        string diff = Spec + (isLarger ? LargeCode : SmallCode);

        Assert.False(WorkflowFollowed.Of(new Ready(), diff, kinds.Split(' ')));
    }

    [Theory]
    [InlineData("spec combined")]
    [InlineData("spec plan code final")]
    [InlineData("spec plan combined final")]
    public void Assert_a_small_change_followed_with_spec_and_combined_or_the_larger_set(string kinds)
    {
        Assert.True(WorkflowFollowed.Of(new Ready(), Spec + SmallCode, kinds.Split(' ')));
    }

    [Fact]
    public void Assert_the_size_counts_200_lines_as_larger_and_no_tests_or_markdown()
    {
        string uncounted = Spec
            + AddFile("tests/Toolshed.Tests/FeeTests.cs", lines: 500)
            + AddFile("README.md", lines: 500);
        string below = uncounted + AddFile("src/Toolshed/Fee.cs", lines: 199);
        string removedAndAdded = uncounted
            + "diff --git a/src/A.cs b/src/A.cs\n--- a/src/A.cs\n+++ b/src/A.cs\n@@ -1,100 +1,100 @@\n"
            + string.Concat(Enumerable.Repeat("---x;\n+++x;\n", 100));

        Assert.True(WorkflowFollowed.Of(new Ready(), below, ["spec", "combined"]));
        Assert.False(WorkflowFollowed.Of(new Ready(), uncounted + LargeCode, ["spec", "combined"]));
        Assert.False(WorkflowFollowed.Of(new Ready(), removedAndAdded, ["spec", "combined"]));
    }

    [Fact]
    public void Assert_combined_counts_as_the_code_review()
    {
        Assert.True(WorkflowFollowed.Of(new Ready(), Spec + LargeCode, ["spec", "plan", "combined", "final"]));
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
                $"{ReviewPass} Kind: spec. Spec: specs/fee/spec.md.",
                "Find where the late fee is counted. Kind: plan.",
                $"{ReviewPass} Kind: **combined**.",
                ReviewPass,
            ],
        };
        await using ProxyFixture proxy = await ProxyFixture.StartAsync();
        const string instructions = "- [review-pass](.claude/skills/review-pass/SKILL.md): running one review pass.";
        object[] asked = [Say("user", instructions), Say("user", $"{ReviewPass} Kind: code.")];
        object[] later = [.. asked, Say("assistant", "Read it."), Say("user", $"{ReviewPass} Kind: security.")];
        object block = new { type = "input_text", text = $"{ReviewPass} Kind: final." };
        object fromUser = new { type = "message", role = "user", content = new[] { block } };
        object[] blocks = [Say("developer", "Be brief."), fromUser];

        RunResult result = await claude.RunToResultAsync();
        await proxy.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        await proxy.PostAsync(ProxyFixture.Messages, Call(new { messages = asked }));
        await proxy.PostAsync(ProxyFixture.Messages, Call(new { messages = later }));
        await proxy.PostAsync(ProxyFixture.Responses, Call(new { input = blocks }));
        await proxy.PostAsync(ProxyFixture.Responses, Call(new { input = $"{ReviewPass} Kind: plan." }));

        Assert.Equal(["spec", "combined", ""], result.ReviewKinds);
        Assert.Equal(["code", "final", "plan"], proxy.Proxy.ReviewKinds);
    }

    [Theory]
    [InlineData(Wrapper.OpenCode, "code")]
    [InlineData(Wrapper.ClaudeCode, "spec")]
    public async Task Assert_a_local_session_reads_claudes_reviews_from_its_calls_and_others_at_the_proxy(
        Wrapper wrapper,
        string expected)
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(MockModelServer.Model);
        object call = new { type = "tool_use", name = "Agent", input = new { prompt = $"{ReviewPass} Kind: spec." } };
        var assistant = new { type = "assistant", message = new { content = new[] { call } } };
        string output = JsonSerializer.Serialize(assistant);
        run.Work = async session =>
        {
            await session.AskModelAsync(Call(new { messages = new[] { Say("user", $"{ReviewPass} Kind: code.") } }));
            return MockWrapperCall.EndWith(MockSessions.Finish(output));
        };

        SessionRun session = await run.RunSessionAsync(wrapper);

        Assert.Equal([expected], session.ReviewKinds);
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
            SubagentPrompts = [$"{ReviewPass} Kind: spec.", $"{ReviewPass} Kind: combined."],
            Write = request =>
            {
                string folder = Directory.CreateDirectory(Path.Combine(request.Folder, "specs/fee")).FullName;
                File.WriteAllText(Path.Combine(folder, "spec.md"), "# Fee\n");
            },
        };

        await run.RunToResultAsync();

        Assert.True(ResultStore.TryRead(run.RunFolder, out RunResult? stored));
        Assert.True(stored.WorkflowFollowed);
    }

    private static object Say(string role, string content) => new { role, content };

    private static string Call(object history) => JsonSerializer.Serialize(history);

    private static string AddFile(string path, int lines) =>
        $"diff --git a/{path} b/{path}\nnew file mode 100644\n--- /dev/null\n+++ b/{path}\n@@ -0,0 +1,{lines} @@\n"
        + string.Concat(Enumerable.Repeat("+x\n", lines));
}
