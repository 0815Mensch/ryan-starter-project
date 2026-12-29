namespace ModelBench.Tests.Mocks;

internal static class ReportColumns
{
    public static string[] Read(string report, string header)
    {
        (int Column, string[][] Rows) table = report
            .Split("\n\n")
            .Where(block => block.StartsWith('|'))
            .Select(block => block.TrimEnd('\n').Split('\n').Select(ReadCells).ToArray())
            .Select(rows => (Column: Array.IndexOf(rows[0], header), Rows: rows))
            .First(candidate => candidate.Column >= 0);
        return [.. table.Rows.Skip(2).Select(row => row[table.Column])];
    }

    private static string[] ReadCells(string row) => [.. row.Trim('|').Split('|').Select(cell => cell.Trim())];
}
