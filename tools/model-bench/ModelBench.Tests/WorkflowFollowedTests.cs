using ModelBench.Judging;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class WorkflowFollowedTests
{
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

    private static string AddFile(string path, int lines) =>
        $"diff --git a/{path} b/{path}\nnew file mode 100644\n--- /dev/null\n+++ b/{path}\n@@ -0,0 +1,{lines} @@\n"
        + string.Concat(Enumerable.Repeat("+x\n", lines));
}
