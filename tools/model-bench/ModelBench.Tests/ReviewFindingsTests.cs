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
}
