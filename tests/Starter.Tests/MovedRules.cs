namespace Starter.Tests;

internal static class MovedRules
{
    public static IReadOnlyList<MovedRule> All { get; } =
    [
        new MovedRule("S112", ["CA2201"]),
        new MovedRule("S818", ["CS0078"]),
        new MovedRule("S1110", ["IDE0047"]),
        new MovedRule("S1116", ["MA0037"]),
        new MovedRule("S1128", ["IDE0005"]),
        new MovedRule("S2290", ["CA1070"]),
        new MovedRule("S2995", ["CA2013"]),
        new MovedRule("S2996", ["CA2019"]),
        new MovedRule("S3217", ["IDE0220"]),
        new MovedRule("S3904", ["CA1016"], IsProjectWide: true),
        new MovedRule("S3984", ["CA1806"]),
        new MovedRule("S3998", ["CA2002"]),
        new MovedRule("S4052", ["CA1058"]),
        new MovedRule("S4423", ["CA5364", "CA5397"]),
        new MovedRule("S5773", ["CA2300"]),
        new MovedRule("S6610", ["CA1866"]),
    ];
}

internal sealed record MovedRule(string SonarId, string[] ReplacementIds, bool IsProjectWide = false);
