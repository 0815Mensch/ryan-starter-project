using System.Globalization;
using System.Text.RegularExpressions;

namespace ModelBench.Judging;

public sealed partial class ScoringGroup
{
    public const int Size = 4;

    private readonly CodeChange[] _changes;

    private ScoringGroup(CodeChange[] changes) => _changes = changes;

    public static IReadOnlyList<ScoringGroup> Split(
        CodeChange reference,
        IReadOnlyList<CodeChange> others,
        Random random) =>
    [
        .. others.Chunk(Size - 1).DefaultIfEmpty([]).Select(chunk =>
        {
            CodeChange[] changes = [reference, .. chunk];
            random.Shuffle(changes);
            return new ScoringGroup(changes);
        }),
    ];

    public string WritePrompt(string rubric, string ticketText) =>
        string.Join(
            "\n\n",
            [
                rubric,
                "# The ticket",
                ticketText.TrimEnd(),
                .. _changes.Select((change, index) => $"## Change {Letter(index)}\n\n{change.Text.TrimEnd()}"),
            ]);

    public IReadOnlyList<GivenPoints> ReadAnswer(string answer)
    {
        Match[] lines = [.. ScoreLine().Matches(answer.ReplaceLineEndings("\n")).Cast<Match>()];
        GivenPoints[] given =
        [
            .. _changes.SelectMany((change, index) => lines
                .Where(line => line.Groups["letter"].Value == Letter(index))
                .Select(line => new GivenPoints(change, ReadPoints(line)))),
        ];
        bool isWhole = lines.Length == _changes.Length
            && given.Select(points => points.Change).Distinct().Count() == _changes.Length;
        return isWhole ? given : [];
    }

    private static string Letter(int index) => ((char)('A' + index)).ToString();

    private static int ReadPoints(Match line) =>
        int.Parse(line.Groups["points"].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex("^(?<letter>[A-Z]): (?<points>[1-5])[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex ScoreLine();
}

public sealed record GivenPoints(CodeChange Change, int Points);
