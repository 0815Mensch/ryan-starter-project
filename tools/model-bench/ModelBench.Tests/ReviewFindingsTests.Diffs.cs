using ModelBench.Running;

namespace ModelBench.Tests;

public sealed partial class ReviewFindingsTests
{
    [Theory]
    [InlineData("```diff\n-x\n+y\n  ```\n- Critical: b\n- Important: c")]
    [InlineData("```diff\n-x\n+y\n- Critical: b\n- Important: c")]
    [InlineData("```diff\n-x\n+y\n- Critical: b\n```diff\n-x\n```\n- Important: c")]
    [InlineData("```diff\n-x\n  ```\n- Critical: b\n```csharp\ncode\n```\n- Important: c")]
    [InlineData("```diff\n-x\n- Critical: b\n```\ncode\n```\n- Important: c")]
    [InlineData("```diff\n-x\n  ```\n### Important\n- b\n```\ncode\n```\n- Important: c")]
    [InlineData("```diff\n-x\n  ```\n- Severity: Critical\n  b\n```\ncode\n```\n- Important: c")]
    public void Assert_a_diff_block_that_is_not_closed_well_hides_no_later_finding(string afterTheFirst) =>
        Assert.Equal(
            ["a", "b", "c"],
            ReviewFindings.Read("Findings:\n- Critical: a\n" + afterTheFirst).Select(finding => finding.Text));

    [Theory]
    [InlineData("### Critical: a\n```diff\n-x\n### Critical: b\n```\ncode\n```")]
    [InlineData("- Critical: a\n  ```diff\n  -x\n- Critical: b\n  ```\n  code\n  ```")]
    public void Assert_a_finding_that_holds_an_open_diff_hides_no_later_finding(string review) =>
        Assert.Equal(["a", "b"], ReviewFindings.Read(review).Select(finding => finding.Text.Split('\n')[0]));

    [Theory]
    [InlineData("```diff\n--- Fee.cs\n-    old, 3\n-  - item\n+    new, 4\n```")]
    [InlineData("  ```diff\n  --- Fee.cs\n  -    old, 3\n  +    new, 4\n  ```")]
    public void Assert_a_proposed_diff_is_no_finding_and_leaves_nothing_unread(string diff)
    {
        string review = $"Findings:\n- Critical: a\n{diff}\n- Minor: b";

        Assert.Equal(["a", "b"], ReviewFindings.Read(review).Select(finding => finding.Text.Split('\n')[0]));
        Assert.Empty(ReviewFindings.ListUnread(review));
    }

    [Theory]
    [InlineData("Findings:\n- Critical: a\n```diff\n-x\n- Fee.cs:9: b\n```", "- Fee.cs:9: b")]
    [InlineData("- Critical:\n  - a\n  ```diff\n  -x\n  - b\n", "- b")]
    [InlineData("- Critical:\n  - a\n  ```diff\n  -x\n  - b\n  ```\n  - c", "- b")]
    [InlineData("### Critical\n```diff\n-x\n- b\n```\n- c", "- b")]
    [InlineData("### The fee\n```diff\n-x\n- Fee.cs:9: b\n```\nSeverity: Critical\n- c", "- Fee.cs:9: b")]
    public void Assert_a_line_after_an_open_diff_that_looks_like_a_finding_is_named(string review, string line) =>
        Assert.Equal([line], ReviewFindings.ListUnread(review));

    [Theory]
    [InlineData("### Important\nThe fee is wrong.", "The fee is wrong.")]
    [InlineData("Severity: Important\nThe fee is wrong.", "The fee is wrong.")]
    [InlineData("**Important**\n\nThe fee is wrong in Fee.cs:9.", "The fee is wrong in Fee.cs:9.")]
    [InlineData("- b\nSeverity: Important", "- b")]
    [InlineData("### Important\n  The fee is wrong.", "The fee is wrong.")]
    [InlineData("### Important\n| Fee.cs:9 | wrong |", "| Fee.cs:9 | wrong |")]
    [InlineData("\nThe fee is wrong.", "The fee is wrong.")]
    [InlineData("\nThe fee is wrong.\n\nVerdict: Clean", "The fee is wrong.")]
    public void Assert_a_line_after_an_open_diff_that_is_in_no_finding_is_named(string afterTheDiff, string line) =>
        Assert.Equal([line], ReviewFindings.ListUnread("- Critical: a\n```diff\n-x\n" + afterTheDiff));

    [Theory]
    [InlineData("### b\nSeverity: Important")]
    [InlineData("- b\n  Severity: Important")]
    [InlineData("- Fee.cs:9: b\n  Severity: Important")]
    [InlineData("### Important\n1. b")]
    public void Assert_a_finding_with_its_severity_below_is_read_after_an_open_diff(string afterTheDiff)
    {
        string review = "Findings:\n- Critical: a\n```diff\n-x\n" + afterTheDiff;

        Assert.Equal(2, ReviewFindings.Read(review).Count);
        Assert.Contains("b", ReviewFindings.Read(review)[1].Text, StringComparison.Ordinal);
        Assert.Empty(ReviewFindings.ListUnread(review));
    }

    [Theory]
    [InlineData("- The fee\n```diff\n- old\n+ new\n```\nSeverity: Critical")]
    [InlineData("- The fee\n  ```diff\n  - old\n  + new\n  ```\n  Severity: Critical")]
    [InlineData("- The fee\n```diff\n- old\n+ new\nSeverity: Critical")]
    public void Assert_a_line_of_a_diff_does_not_take_the_place_of_the_title_above_it(string review) =>
        Assert.StartsWith("The fee", Assert.Single(ReviewFindings.Read(review)).Text, StringComparison.Ordinal);

    [Theory]
    [InlineData("```diff\n-x = 1\nplain context\n+x = 2\n```")]
    [InlineData("```diff\n-x = 1\n- old\nplain context\n```\n```csharp\ncode\n```")]
    public void Assert_a_closed_diff_without_its_leading_spaces_leaves_nothing_unread(string diff) =>
        Assert.DoesNotContain(
            "plain context",
            ReviewFindings.ListUnread($"Findings:\n\n{diff}"));

    [Fact]
    public void Assert_an_item_before_a_second_open_diff_is_named()
    {
        const string review = "Findings:\n- a\nSeverity: Critical\n```diff\n-x\n+y\n\n- b\nSeverity: Important\n\n"
            + "- c\nSeverity: Minor";

        Assert.Equal(["- b", "- c"], ReviewFindings.ListUnread(review));
    }

    [Fact]
    public void Assert_the_other_parts_of_the_answer_after_an_open_diff_are_not_named()
    {
        const string review = "Findings: none\n```diff\n-x\n\nBranches and loops:\n- Fee.cs:3, if: kept: needed\n\n"
            + "Set aside:\n- Fee.cs:4, critical path, out of scope\nVerdict: Clean";

        Assert.Empty(ReviewFindings.ListUnread(review));
    }

    [Fact]
    public void Assert_an_open_diff_before_another_code_block_still_names_its_finding()
    {
        const string review = "Findings:\n- Critical: a\n```diff\n-x\n- Fee.cs:9: b\n```\ncode\n```";

        Assert.Equal(["- Fee.cs:9: b", "code"], ReviewFindings.ListUnread(review));
    }

    [Fact]
    public void Assert_an_introduction_before_a_closed_diff_and_its_finding_is_not_named() =>
        Assert.Empty(ReviewFindings.ListUnread("### Critical\nOne problem.\n```diff\n-x\n```\n- Fee.cs:9 wrong"));

    [Theory]
    [InlineData("Findings:\n")]
    [InlineData("- Critical: a\n```diff\n-x\n")]
    public void Assert_a_heading_with_prose_below_it_is_named_before_a_finding(string start) =>
        Assert.Equal(
            ["### Heading b"],
            ReviewFindings.ListUnread(start + "### Heading b\nFee.cs:9 rounds down.\n- Important: c"));
}
