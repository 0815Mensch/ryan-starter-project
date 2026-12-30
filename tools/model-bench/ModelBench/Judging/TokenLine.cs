using System.Globalization;
using ModelBench.Sessions;

namespace ModelBench.Judging;

internal sealed record TokenLine<TKey>(
    TKey Key,
    string Role,
    string Model,
    int Count,
    IReadOnlyList<RoleUsage> Usages,
    IReadOnlyList<RoleUsage> UsagesOfRole)
{
    private const string WholeTokens = "N0";

    public TokenCount Total =>
        Usages.Aggregate(TokenCount.Zero, (total, usage) => total.Add(usage.Tokens));

    public bool HoldsCutOffRun => UsagesOfRole.Any(usage => !usage.Tokens.IsCostComplete);

    public bool HasCost => Usages.Any(usage => !ModelChoice.IsLocalName(usage.Model));

    public string FormatMean(long total) => FormatMean(total, WholeTokens);

    public string FormatMean(decimal total, string format) =>
        (total / Count).ToString(format, CultureInfo.InvariantCulture);
}

internal static class TokenLines
{
    private const string WholeRun = "whole run";

    private const string AllModels = "all";

    public static IEnumerable<TokenLine<TKey>> SumPerRole<TKey>(
        TKey key,
        IReadOnlyList<RoleUsage> usages,
        int count) =>
        usages
            .GroupBy(usage => (usage.Role, usage.Model))
            .OrderBy(group => group.Key.Role)
            .ThenBy(group => group.Key.Model, StringComparer.Ordinal)
            .Select(group => new TokenLine<TKey>(
                key,
                group.Key.Role.ToString().ToLowerInvariant(),
                group.Key.Model,
                count,
                Usages: [.. group],
                UsagesOfRole: [.. usages.Where(usage => usage.Role == group.Key.Role)]));

    public static TokenLine<TKey> SumWholeRuns<TKey>(TKey key, IReadOnlyList<RoleUsage> usages, int count) =>
        new TokenLine<TKey>(key, WholeRun, AllModels, count, Usages: usages, UsagesOfRole: usages);
}
