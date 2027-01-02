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
    [InlineData("- the fee is wrong (Critical)", "the fee is wrong")]
    [InlineData("- src/A.cs:3: the fee is wrong [Critical].", "src/A.cs:3: the fee is wrong")]
    [InlineData("src/A.cs:3: Critical: the fee is wrong", "src/A.cs:3: the fee is wrong")]
    [InlineData("`src/A.cs:3` - **Critical** - the fee is wrong", "src/A.cs:3: the fee is wrong")]
    [InlineData("src/A.cs:3 (Critical): the fee is wrong", "src/A.cs:3: the fee is wrong")]
    [InlineData("Finding 1: Critical: the fee is wrong", "the fee is wrong")]
    [InlineData("### Finding 1 (Critical): the fee is wrong", "the fee is wrong")]
    [InlineData("> - Critical: the fee is wrong", "the fee is wrong")]
    [InlineData("- `Critical`: the fee is wrong", "the fee is wrong")]
    [InlineData("🔴 Critical: the fee is wrong", "the fee is wrong")]
    [InlineData("• Critical: the fee is wrong", "the fee is wrong")]
    [InlineData("**Critical**\nsrc/A.cs:3: the fee is wrong", "src/A.cs:3: the fee is wrong")]
    [InlineData("Severity: Critical - the fee is wrong", "the fee is wrong")]
    [InlineData("- **Severity:** Critical\n- the fee is wrong", "the fee is wrong")]
    [InlineData("- the fee is wrong\n  Severity: Critical", "the fee is wrong")]
    [InlineData("Findings:\n\n### 1. the fee is wrong\n\n**Severity:** Critical", "the fee is wrong")]
    [InlineData("1. Severity: Critical\n   the fee is wrong", "the fee is wrong")]
    public void Assert_a_finding_in_a_looser_form_is_read(string review, string text) =>
        Assert.Equal(new Finding(Severity.Critical, text), Assert.Single(ReviewFindings.Read(review)));

    [Fact]
    public void Assert_the_paragraphs_under_a_severity_item_are_one_finding() =>
        Assert.Equal(
            [
                new Finding(
                    Severity.Critical,
                    "File: Fee.cs:3\n\n   Problem: the fee is wrong\n\n   Fix: mend it"),
                new Finding(Severity.Minor, "the name is long"),
            ],
            ReviewFindings.Read(
                "1. Severity: Critical\n   File: Fee.cs:3\n\n   Problem: the fee is wrong\n\n   Fix: mend it\n"
                + "2. Severity: Minor\n   the name is long"));

    [Theory]
    [InlineData("Findings:\n### Fee.cs\n#### Critical\n- a\n- b\n\nVerdict: Not clean")]
    [InlineData("## Findings\n\n### Code\n\n**Critical**\n\n1. a\n2. b")]
    [InlineData("Findings:\n### 1. The fee\n- none\n  - Critical: a\n  - Severity: Minor\n- Critical: b")]
    public void Assert_findings_under_a_heading_of_their_own_are_read(string review)
    {
        Assert.Equal(["a", "b"], ReviewFindings.Read(review).Select(finding => finding.Text.Split('\n')[0]));
        Assert.Empty(ReviewFindings.ListUnread(review));
    }

    [Theory]
    [InlineData("Finding", ' ')]
    [InlineData("Finding", '*')]
    [InlineData("1.", ' ')]
    [InlineData("- Critical", ' ')]
    [InlineData("Severity: Critical", ' ')]
    [InlineData("Findings", '*')]
    [InlineData("- Fee.cs:3", ' ')]
    [InlineData("- ", '(')]
    [InlineData("#", ' ')]
    [InlineData("", ' ')]
    public async Task Assert_a_very_long_line_of_a_review_is_read_at_once(string start, char repeated)
    {
        string line = start + new string(repeated, 100_000) + "x";

        await Task.Run(() => ReviewFindings.ListUnread(line), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("```diff\n-x\n+y\n  ```\n- Critical: b\n- Important: c")]
    [InlineData("```diff\n-x\n+y\n  ```\n- Critical: b\n```diff\n-x\n```\n- Important: c")]
    [InlineData("```diff\n-x\n```csharp\n- Critical: b\n- Important: c")]
    [InlineData("```diff\n-x\n+y\n- Critical: b\n- Important: c")]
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
        Assert.Empty(ReviewFindings.ListUnread(review));
    }

    [Fact]
    public void Assert_a_title_with_a_severity_line_is_a_finding_with_all_its_text() =>
        Assert.Equal(
            [
                new Finding(
                    Severity.Critical,
                    "The fee is wrong\n- **Where:** Fee.cs:3\n- **Fix:** round down"),
                new Finding(Severity.Minor, "The name is long\nIt says little."),
            ],
            ReviewFindings.Read(
                "## Findings\n### 1. The fee is wrong\n- **Where:** Fee.cs:3\n- **Severity:** Critical\n"
                + "- **Fix:** round down\n\n### 2. The name is long\nSeverity: Minor\nIt says little."));

    [Theory]
    [InlineData("Set aside:\n- the rounding (minor)")]
    [InlineData("Not checked:\nFee.cs:3 (Minor): the rounding")]
    public void Assert_a_looser_form_in_another_part_is_no_finding(string review)
    {
        Assert.Empty(ReviewFindings.Read(review));
        Assert.Empty(ReviewFindings.ListUnread(review));
    }

    [Theory]
    [InlineData("Findings:\n- Critical: a\n- Fee.cs:9: the day is wrong", "- Fee.cs:9: the day is wrong")]
    [InlineData("Findings:\n- Major: the day is wrong", "- Major: the day is wrong")]
    [InlineData("Findings:\nThere are no tests for the late fee.", "There are no tests for the late fee.")]
    [InlineData("Findings:\nI found no null check in Fee.cs:3.\nIt is needed.", "I found no null check in Fee.cs:3.")]
    [InlineData("Findings: the day is wrong\nVerdict: Clean", "Findings: the day is wrong")]
    [InlineData("Findings:\n\n### 1. The day is wrong\n", "### 1. The day is wrong")]
    [InlineData("### Critical\nThe day is wrong.\n\nVerdict: Clean", "The day is wrong.")]
    [InlineData("- critical bug in Fee.cs:3", "- critical bug in Fee.cs:3")]
    [InlineData("Findings:\n| Level | What |\n|---|---|\n| High | the day is wrong |", "| High | the day is wrong |")]
    public void Assert_a_line_that_looks_like_a_finding_and_is_not_read_is_named(string review, string line) =>
        Assert.Equal(line, Assert.Single(ReviewFindings.ListUnread(review)));

    [Theory]
    [InlineData("Findings: none")]
    [InlineData("Findings:\n- none\n\nVerdict: Clean")]
    [InlineData("Findings:\nThere are no findings.")]
    [InlineData("Findings:\nThere are no Critical or Important findings.")]
    [InlineData("Findings:\nI found nothing wrong.")]
    [InlineData("Findings:\n### Critical\n- a\n### Minor\n- b")]
    [InlineData("Findings:\n### 1. The fee\n- Critical: a")]
    [InlineData("Findings:\n---\n```\n- Critical: a\n```")]
    [InlineData("Both files were read, Fee.cs:3 too.\nVerdict: Clean")]
    [InlineData("Set aside:\n- an important line, Fee.cs:3")]
    [InlineData("Not checked: the build\n- Fee.cs:3, a minor path")]
    [InlineData("### Critical\nBoth are in the fee.\n- a")]
    [InlineData("Findings:\n- Critical: a\n\nVerdict: Not clean\nFee.cs:3 should be mended first.")]
    [InlineData("## Findings\n\n- none\n\nVerdict: Clean")]
    [InlineData("**Findings**\n\n- Critical: a")]
    [InlineData("Findings:\nNo Critical or Important findings were found.")]
    [InlineData("Findings:\nI have no findings.")]
    [InlineData("Findings:\nNo bugs found.")]
    [InlineData("## Findings\n- none\n\n## Branches and loops (kind code)\n- Fee.cs:3, if, kept: an important guard")]
    public void Assert_what_is_no_finding_or_is_read_is_not_named(string review) =>
        Assert.Empty(ReviewFindings.ListUnread(review));

    [Theory]
    [InlineData("### Critical\n- the fee is wrong\n\n- the day is wrong")]
    [InlineData("## Critical findings (2)\n\nBoth are in Fee.cs:\n1. the fee is wrong\n2. the day is wrong")]
    [InlineData("**Critical:**\n- the fee is wrong\n- the day is wrong")]
    [InlineData("Critical findings:\n- the fee is wrong\n- the day is wrong\n\nSet aside:\n- the name")]
    [InlineData("- Critical:\n  - the fee is wrong\n  - the day is wrong\n- the name")]
    [InlineData("- Severity: Critical\n  - the fee is wrong\n  - the day is wrong")]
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
