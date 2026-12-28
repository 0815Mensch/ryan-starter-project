namespace Starter.Tests;

internal static class MovedRules
{
    public static IReadOnlyList<MovedRule> All { get; } =
    [
        new MovedRule("S1116", ["MA0037"]),
    ];
}

internal sealed record MovedRule(string SonarId, string[] ReplacementIds, bool IsProjectWide = false);
