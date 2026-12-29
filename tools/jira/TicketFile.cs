using System.Text;

namespace Tools;

internal sealed record TicketFile(string? Summary, AdfNode? Description)
{
    private const string SummaryStart = "Summary:";

    private static readonly UTF8Encoding StrictUtf8 =
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    public static TicketFile Read(string file)
    {
        List<string> lines = [.. ReadAllLines(file)];
        string? summary = TakeSummary(lines);
        if (summary is "")
        {
            throw Refuse($"{file} has nothing after {SummaryStart}.");
        }

        if (!JiraMarkup.TryParse(lines, out AdfNode? document))
        {
            throw Refuse($"{file} has a code block without its closing ```.");
        }

        AdfNode? description = document.Value.Content is [] ? null : document;
        return (summary, description) is (null, null)
            ? throw Refuse($"{file} holds no text.")
            : new TicketFile(summary, description);
    }

    public static string[] ReadAllLines(string file)
    {
        try
        {
            return File.ReadAllLines(file, StrictUtf8);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw Refuse($"Cannot read {file}: {failure.Message}");
        }
    }

    private static string? TakeSummary(List<string> lines)
    {
        int at = lines.FindIndex(line => line.StartsWith(SummaryStart, StringComparison.Ordinal));
        if (at < 0)
        {
            return null;
        }

        string summary = lines[at][SummaryStart.Length..].Trim();
        lines.RemoveAt(at);
        return summary;
    }

    private static ProblemException Refuse(string message) => new ProblemException(ExitCode.WrongUsage, message);
}
