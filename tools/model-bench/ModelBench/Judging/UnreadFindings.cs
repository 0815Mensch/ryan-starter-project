using static ModelBench.Judging.RunFigures;

namespace ModelBench.Judging;

internal static class UnreadFindings
{
    private const string Heading = "Lines that look like a finding and could not be read, so they count in no figure:";

    private const int MaxShownLength = 300;

    public static IEnumerable<string> Say(IEnumerable<JudgedReview> reviews)
    {
        string[] lines =
        [
            .. reviews
                .Select(judged => judged.Review)
                .OrderBy(review => review.Setup, StringComparer.Ordinal)
                .ThenBy(review => review.Ticket, StringComparer.Ordinal)
                .ThenBy(review => review.Case, StringComparer.Ordinal)
                .ThenBy(review => review.Repeat)
                .SelectMany(review => JudgedReview.ListUnread(review).Select(line =>
                    $"- {review.Setup}, {review.Ticket} {review.Case}, repeat {Format(review.Repeat)}: {Quote(line)}")),
        ];
        return lines.Length == 0 ? [] : [Heading, string.Join('\n', lines)];
    }

    private static string Quote(string line)
    {
        string shown = line.Length > MaxShownLength ? $"{line[..MaxShownLength]}..." : line;
        return $"`{shown.Replace('`', '\'')}`";
    }
}
