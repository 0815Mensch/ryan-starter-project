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

    [GeneratedRegex("^(?<letter>[A-Z]): (?<points>[1-5])[ \t]*$", RegexOptions.Multiline)]
    internal static partial Regex ScoreLine();

    [GeneratedRegex(
        "^(?<letter>[A-Z]): (?<points>[1-5])[ \t]+[-\u2013\u2014][ \t]+(?<reason>\\S.*?)[ \t]*$",
        RegexOptions.Multiline)]
    internal static partial Regex ReasonedScoreLine();

    private static IEnumerable<ScoringGroup<T>> Deal<T>(T reference, T[] others, Random random)
        where T : IScoredText
    {
        random.Shuffle(others);
        return others.Chunk(Size - 1).DefaultIfEmpty([]).Select(chunk =>
        {
            T[] members = [reference, .. chunk];
            random.Shuffle(members);
            return new ScoringGroup<T>(members);
        });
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

    public bool TryReadAnswer(string answer, Regex scoreLine, out IReadOnlyList<GivenPoints<T>> given)
    {
        Match[] lines = [.. scoreLine.Matches(answer.ReplaceLineEndings("\n")).Cast<Match>()];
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
