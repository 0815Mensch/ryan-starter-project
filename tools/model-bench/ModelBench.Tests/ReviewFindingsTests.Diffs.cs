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

    [Fact]
    public void Assert_an_open_diff_before_another_code_block_still_names_its_finding()
    {
        const string review = "Findings:\n- Critical: a\n```diff\n-x\n- Fee.cs:9: b\n```\ncode\n```";

        Assert.Equal(["- Fee.cs:9: b", "code"], ReviewFindings.ListUnread(review));
    }
}
