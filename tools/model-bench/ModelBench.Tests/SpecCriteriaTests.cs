using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SpecCriteriaTests
{
    private const string EdgeCase = "  - A tool returned on its due day is not late.";

    private const string Second =
        "- [ ] 2. Given two late days,\n  then the fee is 100 cents.\n\n  A day ends at midnight.";

    private const string Approved =
        "# Fee\n\n## Description\nLate tools cost a fee.\n\n## Scope\nThe late fee.\n\n"
        + $"## Acceptance criteria\n{MockRepository.Criterion}\n{EdgeCase}\n{Second}\n";

    [Fact]
    public void Assert_a_ticked_box_changes_nothing()
    {
        Assert.True(IsKept(Approved.Replace("[ ]", "[x]", StringComparison.Ordinal)));
        Assert.True(IsKept(Approved.Replace("[ ]", "[X]", StringComparison.Ordinal)));
    }

    [Fact]
    public void Assert_a_finalized_spec_without_scope_and_plan_keeps_its_criteria()
    {
        string finalized =
            "# Fee\n\n## Description\nA late tool costs its member a fee.\n\n## Acceptance criteria\n\n"
            + $"### One day\n\n{MockRepository.Criterion}\n{EdgeCase}\n\n### More days\n\n{Second}\n"
            + "- [x] 3. Given an early tool, then the fee is 0 cents.\n";

        Assert.True(IsKept(finalized));
    }

    [Fact]
    public void Assert_a_rewrapped_criterion_keeps_its_words()
    {
        string rewrapped = Approved
            .Replace("then the fee is 50", "then the\n      fee  is 50", StringComparison.Ordinal)
            .Replace("days,\n  then", "days, then", StringComparison.Ordinal)
            .Replace("\n", "\r\n", StringComparison.Ordinal);

        Assert.True(IsKept(rewrapped));
    }

    [Theory]
    [InlineData(Second, "")]
    [InlineData("2. Given", "3. Given")]
    [InlineData("100 cents", "90 cents")]
    [InlineData("- [ ] 1.", "- 1.")]
    public void Assert_a_missing_renumbered_or_reworded_criterion_is_not_kept(string from, string to)
    {
        Assert.False(IsKept(Approved.Replace(from, to, StringComparison.Ordinal)));
        Assert.False(SpecCriteria.AreKept(Approved, written: null));
    }

    [Theory]
    [InlineData("is not late", "is late")]
    [InlineData(EdgeCase + "\n", "")]
    [InlineData("ends at midnight", "ends at noon")]
    [InlineData(EdgeCase, "- A tool returned on its due day is not late.")]
    public void Assert_a_changed_edge_case_under_a_criterion_is_not_kept(string from, string to)
    {
        Assert.False(IsKept(Approved.Replace(from, to, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("## Plan\n")]
    [InlineData("## Plan\n\n### Slice 1\n")]
    [InlineData("## Plan\r\n")]
    public void Assert_a_criterion_found_only_under_the_plan_is_not_kept(string heading)
    {
        string moved = Approved.Replace(Second, "", StringComparison.Ordinal);

        Assert.False(IsKept($"{moved}\n{heading}{Second}\n"));
        Assert.True(IsKept($"{moved}\n{heading}Slice 1.\n\n## More criteria\n{Second}\n"));
    }

    [Fact]
    public void Assert_the_criteria_of_every_approved_spec_are_read()
    {
        RepositoryFiles files = new RepositoryFiles(Fixture.Locate("../../../.."));
        string format = File.ReadAllText(
            Path.Combine(files.LocateSkillFolder("spec-driven-development"), "SKILL.md"));
        string[] approved =
        [
            .. Ticket.ReadAll(files.BenchFolder)
                .Where(ticket => File.Exists(ticket.SpecFile))
                .Select(ticket => ticket.SpecText),
        ];

        Assert.NotEmpty(approved);
        Assert.All(
            approved.Prepend(format.ReplaceLineEndings("\n")),
            spec =>
            {
                string[] lines = spec.Split('\n');
                string[] boxes = [.. lines.Where(line => line.StartsWith("- [", StringComparison.Ordinal))];
                Assert.NotEmpty(boxes);
                Assert.All(
                    boxes,
                    box => Assert.False(
                        SpecCriteria.AreKept(spec, string.Join('\n', lines.Where(line => line != box)))));
            });
    }

    private static bool IsKept(string written) => SpecCriteria.AreKept(Approved, written);
}
