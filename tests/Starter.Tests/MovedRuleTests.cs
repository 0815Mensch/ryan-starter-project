namespace Starter.Tests;

public sealed class MovedRuleTests(ExampleProjectBuild example) : IClassFixture<ExampleProjectBuild>
{
    [Fact]
    public void Assert_every_form_of_a_moved_rule_is_reported_by_its_replacement()
    {
        IEnumerable<string> unreported = MovedRules.All.SelectMany(rule => ExampleProject.FindForms(rule)
            .Where(form => !FindIds(form).Intersect(rule.ReplacementIds).Any()));

        Assert.Empty(unreported);
    }

    [Fact]
    public void Assert_every_replacement_of_a_moved_rule_reports()
    {
        IEnumerable<string> silent = MovedRules.All.SelectMany(rule => rule.ReplacementIds
            .Except(ExampleProject.FindForms(rule).SelectMany(FindIds))
            .Select(id => $"{rule.SonarId} {id}"));

        Assert.Empty(silent);
    }

    [Fact]
    public void Assert_no_moved_rule_reports()
    {
        IEnumerable<Finding> stillReported = example.Findings
            .Where(finding => MovedRules.All.Any(rule => rule.SonarId == finding.Id));

        Assert.Empty(stillReported);
    }

    private IEnumerable<string> FindIds(string file) =>
        example.Findings.Where(finding => finding.File == file).Select(finding => finding.Id);
}
