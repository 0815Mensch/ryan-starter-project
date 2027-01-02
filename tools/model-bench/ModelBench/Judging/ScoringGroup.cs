using System.Globalization;
using System.Text.RegularExpressions;

namespace ModelBench.Judging;

public static partial class ScoringGroup
{
    public const int Size = 4;

    public static IReadOnlyList<ScoringGroup<T>> Plan<T>(
        MissingScores<T> reference,
        IReadOnlyList<MissingScores<T>> others,
        Random random)
        where T : IScoredText =>
    [
        .. Enumerable.Range(1, others.Append(reference).Max(missing => missing.Count)).SelectMany(round => Deal(
            reference.Member,
            [.. others.Where(missing => missing.Count >= round).Select(missing => missing.Member)],
            random)),
    ];

    [GeneratedRegex(
        @"^[ \t]*([-*+>][ \t]+)?[*_`]*((?i:change|spec)[ \t]+)?(?<letter>[A-Z])[*_`]*[:.)]"
        + @"[*_` \t]*(?<points>[1-5])(/5)?[*_`]*[ \t]*[-–—:.;][*_`]*[ \t]+(?<reason>\S.*?)[ \t]*$",
        RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    internal static partial Regex ScoreLine();

    private static IEnumerable<ScoringGroup<T>> Deal<T>(T reference, T[] others, Random random)
        where T : IScoredText
    {
        random.Shuffle(others);
        return SplitBySize(others).DefaultIfEmpty([]).Select(part =>
        {
            T[] members = [reference, .. part];
            random.Shuffle(members);
            return new ScoringGroup<T>(members);
        });
    }

    private static List<List<T>> SplitBySize<T>(T[] others)
        where T : IScoredText
    {
        List<List<T>> parts = [];
        foreach (T other in others)
        {
            bool fits = parts.Count > 0
                && parts[^1].Count < Size - 1
                && ScoredSize.FitsInOneGroup([.. parts[^1], other]);
            if (fits)
            {
                parts[^1].Add(other);
            }
            else
            {
                parts.Add([other]);
            }
        }

        return parts;
    }
}

public sealed class ScoringGroup<T>(IReadOnlyList<T> members)
    where T : IScoredText
{
    public string WritePrompt(IReadOnlyList<string> opening, Func<string, string> writeHeading) =>
        string.Join(
            "\n\n",
            [
                .. opening.Select(part => part.TrimEnd()),
                .. members.Select((member, index) =>
                    $"{writeHeading(NameLetter(index))}\n\n{member.Text.TrimEnd()}"),
            ]);

    public bool TryReadAnswer(string answer, out IReadOnlyList<GivenPoints<T>> given)
    {
        Match[] lines = [.. ScoringGroup.ScoreLine().Matches(answer.ReplaceLineEndings("\n")).Cast<Match>()];
        given =
        [
            .. members.SelectMany((member, index) => lines
                .Where(line => line.Groups["letter"].Value == NameLetter(index))
                .Select(line => new GivenPoints<T>(member, ReadPoints(line), line.Groups["reason"].Value))),
        ];
        return lines.Length == members.Count
            && given.Select(points => points.Member).Distinct().Count() == members.Count;
    }

    private static string NameLetter(int index) => ((char)('A' + index)).ToString();

    private static int ReadPoints(Match line) =>
        int.Parse(line.Groups["points"].Value, CultureInfo.InvariantCulture);
}

public sealed record GivenPoints<T>(T Member, int Points, string Reason);

public sealed record MissingScores<T>(T Member, int Count);
