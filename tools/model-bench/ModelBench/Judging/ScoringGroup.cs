using System.Globalization;
using System.Text.RegularExpressions;

namespace ModelBench.Judging;

public static partial class ScoringGroup
{
    public const int Size = 4;

    public static IReadOnlyList<ScoringGroup<T>> Split<T>(T reference, IReadOnlyList<T> others, Random random)
        where T : IScoredText =>
    [
        .. others.Chunk(Size - 1).DefaultIfEmpty([]).Select(chunk =>
        {
            T[] members = [reference, .. chunk];
            random.Shuffle(members);
            return new ScoringGroup<T>(members);
        }),
    ];

    [GeneratedRegex("^(?<letter>[A-Z]): (?<points>[1-5])[ \t]*$", RegexOptions.Multiline)]
    internal static partial Regex ScoreLine();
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
                .Select(line => new GivenPoints<T>(member, ReadPoints(line)))),
        ];
        return lines.Length == members.Count
            && given.Select(points => points.Member).Distinct().Count() == members.Count;
    }

    private static string NameLetter(int index) => ((char)('A' + index)).ToString();

    private static int ReadPoints(Match line) =>
        int.Parse(line.Groups["points"].Value, CultureInfo.InvariantCulture);
}

public sealed record GivenPoints<T>(T Member, int Points);
