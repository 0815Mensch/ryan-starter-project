using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static class FallbackNotes
{
    private const string Heading = "## Not run without skills";

    public static string Say(Setup skilled, string refusal) => refusal.Length == 0
        ? $"{skilled.FolderName}: fails nearly everything with skills, so it also runs without them."
        : $"{skilled.FolderName}: fails nearly everything with skills, and is not run without them. {refusal}";

    public static IEnumerable<string> ListRefused(ReportInputs inputs) => ListRefused(inputs.Results
        .Where(run => run.Tier == 1 && inputs.IsCurrent(run))
        .GroupBy(run => (run.Setup, run.Place, run.Key.Shared))
        .Where(group => Ladder.FailsNearlyEverything([.. group]))
        .Select(group => Setup.FromFolderName(group.Key.Setup))
        .Where(setup => setup.UsesSkills));

    public static IEnumerable<string> ListRefused(IEnumerable<Setup> due)
    {
        string[] lines =
        [
            .. due
                .Select(setup => (Skilled: setup, Refusal: setup.WithoutSkills().RefuseUnbuilt()))
                .Where(pair => pair.Refusal.Length > 0)
                .Select(pair => $"- {Say(pair.Skilled, pair.Refusal)}")
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
        return lines.Length == 0 ? [] : [Heading, string.Join('\n', lines)];
    }
}
