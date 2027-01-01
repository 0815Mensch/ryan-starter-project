using System.Globalization;
using static ModelBench.Judging.Report;

namespace ModelBench.Judging;

internal static class ReferenceSpread
{
    private static readonly Column<ReferenceScore>[] Columns =
    [
        new Column<ReferenceScore>("Ticket", reference => reference.Ticket),
        new Column<ReferenceScore>("Scores", reference => Format(reference.Score.Points.Count)),
        new Column<ReferenceScore>("Lowest", reference => Format(reference.Score.Points.Min())),
        new Column<ReferenceScore>("Highest", reference => Format(reference.Score.Points.Max())),
        new Column<ReferenceScore>("Mean", reference => FormatAverage([reference.Score.Mean])),
    ];

    public static IEnumerable<string> Write(string heading, IReadOnlyList<ReferenceScore> references) =>
        references.Count == 0
            ? []
            : [heading, FormatTable(Columns, references.OrderBy(line => line.Ticket, StringComparer.Ordinal))];

    private static string Format(int number) => number.ToString(CultureInfo.InvariantCulture);
}
