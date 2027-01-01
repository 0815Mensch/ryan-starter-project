using ModelBench.Running;

namespace ModelBench.Tests;

public sealed class ReviewFindingsTests
{
    [Fact]
    public void Assert_findings_are_read_with_their_severity()
    {
        IReadOnlyList<Finding> findings = ReviewFindings.Read(
            "- Critical: Fee.cs:4: The fee is wrong.\r\n"
            + "**Important**: No test for the due day.\n"
            + "  * minor: The name is vague.\n"
            + "- **IMPORTANT:** _cents is changed twice.");

        Assert.Equal(
            [
                new Finding(Severity.Critical, "Fee.cs:4: The fee is wrong."),
                new Finding(Severity.Important, "No test for the due day."),
                new Finding(Severity.Minor, "The name is vague."),
                new Finding(Severity.Important, "_cents is changed twice."),
            ],
            findings);
    }

    [Theory]
    [InlineData("Findings: Important, Fee.cs:4, the fee is wrong.")]
    [InlineData("**Findings:** Important, Fee.cs:4, the fee is wrong.")]
    public void Assert_a_finding_on_the_findings_line_is_read(string review) =>
        Assert.Equal(Severity.Important, Assert.Single(ReviewFindings.Read(review)).Severity);

    [Theory]
    [InlineData("1. Important, Fee.cs:4, the fee is wrong.")]
    [InlineData("- Important, tests, the fee test is missing")]
    [InlineData("Important, tests, the fee test is missing")]
    [InlineData("2) Important: the fee is wrong.")]
    [InlineData("1. **Important** Fee.cs:4: the fee is wrong.")]
    [InlineData("**1. Important:** the fee is wrong.")]
    [InlineData("Findings: 1. Important, Fee.cs:4, the fee is wrong.")]
    public void Assert_a_numbered_finding_is_read(string review) =>
        Assert.Equal(Severity.Important, Assert.Single(ReviewFindings.Read(review)).Severity);

    [Theory]
    [InlineData("Findings: none")]
    [InlineData("# Findings")]
    [InlineData("## Critical")]
    [InlineData("**Critical**\n\nVerdict: Clean")]
    [InlineData("- none")]
    [InlineData("Verdict: Not clean")]
    [InlineData("No Critical finding.")]
    [InlineData("Importantly, the fee is right.")]
    [InlineData("")]
    public void Assert_lines_without_a_severity_are_no_findings(string review) =>
        Assert.Empty(ReviewFindings.Read(review));

    [Theory]
    [InlineData("- [Critical] src/A.cs:3: the fee is wrong", "src/A.cs:3: the fee is wrong")]
    [InlineData("1. **[Critical]**: the fee is wrong", "the fee is wrong")]
    [InlineData("(Critical) - the fee is wrong", "the fee is wrong")]
    [InlineData("- src/A.cs:3 (Critical): the fee is wrong", "src/A.cs:3: the fee is wrong")]
    [InlineData("- **src/A.cs:3** [Critical] — the fee is wrong", "src/A.cs:3: the fee is wrong")]
    [InlineData("- **Criterion 3 (Critical):** the fee is wrong", "Criterion 3: the fee is wrong")]
    [InlineData("| Critical | src/A.cs:3 | the fee is wrong |", "src/A.cs:3, the fee is wrong")]
    [InlineData("| 1 | **Critical** | the fee is wrong |", "the fee is wrong")]
    [InlineData("| src/A.cs:3 | Critical | the fee is wrong |", "src/A.cs:3, the fee is wrong")]
    [InlineData("#### Critical: the fee is wrong", "the fee is wrong")]
    [InlineData("Critical — the fee is wrong", "the fee is wrong")]
    [InlineData("Critical (src/A.cs:3): the fee is wrong", "(src/A.cs:3): the fee is wrong")]
    [InlineData("- Critical src/A.cs:3: the fee is wrong", "src/A.cs:3: the fee is wrong")]
    [InlineData("Critical, Description, the fee is wrong", "Description, the fee is wrong")]
    public void Assert_other_forms_of_a_finding_are_read(string review, string text) =>
        Assert.Equal(new Finding(Severity.Critical, text), Assert.Single(ReviewFindings.Read(review)));

    [Theory]
    [InlineData("### Critical\n- the fee is wrong\n\n- the day is wrong")]
    [InlineData("## Critical findings (2)\n\nBoth are in Fee.cs:\n1. the fee is wrong\n2. the day is wrong")]
    [InlineData("**Critical:**\n- the fee is wrong\n- the day is wrong")]
    [InlineData("Critical findings:\n- the fee is wrong\n- the day is wrong\n\nSet aside:\n- the name")]
    [InlineData("- Critical:\n  - the fee is wrong\n  - the day is wrong\n- the name")]
    [InlineData("### Critical\n- the fee is wrong\n- the day is wrong\n### Notes\n- the name")]
    [InlineData("### Critical\n- the fee is wrong\n- the day is wrong\nVerdict: Not clean\n- the name")]
    public void Assert_the_bullets_under_a_severity_are_its_findings(string review) =>
        Assert.Equal(
            [
                new Finding(Severity.Critical, "the fee is wrong"),
                new Finding(Severity.Critical, "the day is wrong"),
            ],
            ReviewFindings.Read(review));

    [Fact]
    public void Assert_another_finding_ends_the_bullets_under_a_severity() =>
        Assert.Equal(
            [
                new Finding(Severity.Minor, "the name is long"),
                new Finding(Severity.Critical, "the fee is wrong"),
            ],
            ReviewFindings.Read("### Minor\n- the name is long\nCritical: the fee is wrong\n- in Fee.cs"));

    [Fact]
    public void Assert_a_finding_keeps_its_continuation_lines()
    {
        IReadOnlyList<Finding> findings = ReviewFindings.Read(
            "- Critical: Fee.cs:4: the fee is wrong\r\n"
            + "when the day is the due day.\r\n"
            + "\r\n"
            + "  - Fix: compare with >.\r\n"
            + "- Important: no test\r\n"
            + "\r\n"
            + "That is all.\r\n");

        Assert.Equal(
            [
                new Finding(
                    Severity.Critical,
                    "Fee.cs:4: the fee is wrong\nwhen the day is the due day.\n\n  - Fix: compare with >."),
                new Finding(Severity.Important, "no test"),
            ],
            findings);
    }

    [Theory]
    [InlineData("- Critical: the fee is wrong\nSet aside: none")]
    [InlineData("- Critical: the fee is wrong\n**Set aside**\nthe name")]
    [InlineData("- Critical: the fee is wrong\nBranches and loops: none")]
    [InlineData("- Critical: the fee is wrong\n## Notes")]
    [InlineData("- Critical: the fee is wrong\n- the name is long")]
    [InlineData("- Critical: the fee is wrong\n```\n\nVerdict: Not clean")]
    [InlineData("- Critical: the fee is wrong\nVerdict: Not clean")]
    public void Assert_a_finding_ends_before_what_does_not_belong_to_it(string review) =>
        Assert.Equal("the fee is wrong", Assert.Single(ReviewFindings.Read(review)).Text);

    [Theory]
    [InlineData("Critical: none")]
    [InlineData("Critical (0): none")]
    [InlineData("**Critical** (must fix): none")]
    [InlineData("Important findings (0): none")]
    [InlineData("[Critical] (0): none")]
    [InlineData("Important: None identified.")]
    [InlineData("Critical: no issues found")]
    [InlineData("Critical: none found in the change.")]
    [InlineData("Minor: no findings in this diff")]
    [InlineData("### Important\n- No issues.")]
    [InlineData("- **Important:** None.")]
    [InlineData("Important findings: none found")]
    [InlineData("- [Critical] none")]
    [InlineData("Critical: none (the fee is right)")]
    [InlineData("Critical: -")]
    [InlineData("| Critical | 0 |")]
    [InlineData("| Important | none |")]
    [InlineData("| Severity | Finding |\n|---|---|")]
    [InlineData("### Critical\n- none")]
    [InlineData("### Critical\n\nNothing here.\n\nVerdict: Clean")]
    [InlineData("Important to note: the fee is right.")]
    [InlineData("Critical paths are covered.")]
    [InlineData("Minor-unit amounts are kept as cents.")]
    [InlineData("Important, however, is that the tests pass.")]
    [InlineData("Critical, Important and Minor findings: none")]
    [InlineData("- Critical, Important: none")]
    [InlineData("Important: none - the tests cover it")]
    [InlineData("Important: none. The tests cover it.")]
    [InlineData("| Critical | Important | Minor |\n|---|---|---|\n| 0 | 0 | 0 |")]
    public void Assert_none_lines_and_prose_are_no_findings(string review) =>
        Assert.Empty(ReviewFindings.Read(review));

    [Theory]
    [InlineData("Critical: no issues with the build, but the tax is wrong")]
    [InlineData("Important: None of the tests run the new branch")]
    [InlineData("Critical: Nothing checks the input")]
    [InlineData("Critical (0): the fee is wrong")]
    public void Assert_a_finding_that_starts_like_none_is_read(string review) =>
        Assert.Single(ReviewFindings.Read(review));
}
