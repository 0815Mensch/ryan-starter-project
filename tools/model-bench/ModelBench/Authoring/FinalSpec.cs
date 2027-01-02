using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Judging;

namespace ModelBench.Authoring;

public static partial class FinalSpec
{
    private static readonly string[] Sections = ["## Description", "## Acceptance criteria"];

    public static string FindFaultOf(Ticket ticket)
    {
        if (!File.Exists(ticket.FinalSpecFile))
        {
            return $"there is no {Path.GetFileName(ticket.FinalSpecFile)}";
        }

        string approved = File.Exists(ticket.SpecFile) ? ticket.SpecText : "";
        return FindFault(approved, ticket.ShowingFinalSpec().SpecText);
    }

    public static string FindFault(string approved, string written)
    {
        if (written.Trim().Length == 0)
        {
            return "it is gone, empty or no plain file";
        }

        if (written == approved)
        {
            return "it is not finalized: it is the approved text";
        }

        string[] sections = [.. Section().Matches(written).Select(match => match.Value.TrimEnd())];
        if (!sections.SequenceEqual(Sections, StringComparer.Ordinal))
        {
            return $"it is not finalized: its sections are '{string.Join("', '", sections)}', "
                + $"not '{string.Join("', '", Sections)}'";
        }

        return SpecCriteria.AreKept(approved, written)
            ? ""
            : "it loses or changes a criterion of the approved spec";
    }

    public static string KeepChangeOfSpec(string change, string ticketName)
    {
        string spec = Ticket.LocateSpecInCopy(ticketName);
        string header = $"diff --git a/{spec} b/{spec}\n";
        return string.Concat(FileChange().Split(change).Where(one => one.StartsWith(header, StringComparison.Ordinal)));
    }

    [GeneratedRegex("""^## .*$""", RegexOptions.Multiline)]
    private static partial Regex Section();

    [GeneratedRegex("""(?=^diff --git )""", RegexOptions.Multiline)]
    private static partial Regex FileChange();
}
