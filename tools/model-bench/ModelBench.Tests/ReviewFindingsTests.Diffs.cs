using ModelBench.Running;

namespace ModelBench.Tests;

public sealed partial class ReviewFindingsTests
{
    [Theory]
    [InlineData("```diff\n-x\n- Critical: b\n```\ncode\n```")]
    [InlineData("```diff\n-x\n  ```\n- Critical: b\n```\ncode\n```")]
    [InlineData("```diff\n-x\n- Critical: b\n+y\n```")]
    public void Assert_a_finding_that_may_be_a_line_of_a_diff_is_named(string afterTheFirst) =>
        Assert.Contains("- Critical: b", ReviewFindings.ListUnread("Findings:\n- Critical: a\n" + afterTheFirst));

    [Fact]
    public void Assert_a_proposed_diff_leaves_nothing_unread() =>
        Assert.Empty(ReviewFindings.ListUnread("Findings:\n- Critical: a\n```diff\n--- Fee.cs\n-x, 3\n+y, 4\n```"));

    [Theory]
    [InlineData("```diff\n-x\n+y\n  ```\n- Critical: b\n- Important: c")]
    [InlineData("```diff\n-x\n+y\n  ```\n- Critical: b\n```diff\n-x\n```\n- Important: c")]
    [InlineData("```diff\n-x\n```csharp\n- Critical: b\n- Important: c")]
    [InlineData("```diff\n-x\n+y\n- Critical: b\n- Important: c")]
    [InlineData("```diff\n-x\n+y\n- Critical: b\n```diff\n-x\n```\n- Important: c")]
    [InlineData("```diff\n-x\n  ```\n- Critical: b\n```csharp\ncode\n```\n- Important: c")]
    [InlineData("```diff\n-x\n- Critical: b\n```csharp\ncode\n```\n- Important: c")]
    public void Assert_a_diff_block_that_is_not_closed_well_hides_no_later_finding(string afterTheFirst) =>
        Assert.Equal(
            ["a", "b", "c"],
            ReviewFindings.Read("Findings:\n- Critical: a\n" + afterTheFirst).Select(finding => finding.Text));

    [Theory]
    [InlineData("```diff\n--- src/Fee.cs\n- Critical: old, Fee.cs:3\n+ new\n```\n- Minor: b", "a")]
    [InlineData(
        "  ```diff\n  - Critical: old\n  + new\n  ```\n- Minor: b",
        "a\n  ```diff\n  - Critical: old\n  + new\n  ```")]
    [InlineData("````diff\n```\n- Critical: old\n````\n- Minor: b", "a")]
    [InlineData("```diff\n ```\n- Critical: old\n```\n- Minor: b", "a")]
    public void Assert_the_lines_of_a_proposed_diff_are_no_findings(string afterTheFirst, string first)
    {
        string review = "Findings:\n- Important: a\n" + afterTheFirst;

        Assert.Equal([first, "b"], ReviewFindings.Read(review).Select(finding => finding.Text));
    }
}
