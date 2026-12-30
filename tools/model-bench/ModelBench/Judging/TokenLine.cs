using System.Globalization;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Judging;

internal sealed record TokenLine<TKey>(
    TKey Key,
    IReadOnlyList<RoleUsage> Usages,
    int Count,
    Role Role,
    string Model,
    TokenCount Total)
{
    private const string WholeTokens = "N0";

    public bool HoldsCutOffRun => Usages.Any(usage => usage.Role == Role && !usage.Tokens.IsCostComplete);

    public string FormatMean(long total) => FormatMean(total, WholeTokens);

    public string FormatMean(decimal total, string format) =>
        (total / Count).ToString(format, CultureInfo.InvariantCulture);
}
