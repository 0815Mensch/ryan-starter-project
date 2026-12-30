using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static partial class WriterBrief
{
    public const string FileName = "writer-skills.md";

    private static readonly Dictionary<string, string> Sections = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["STORY"] = "Story",
        ["IN SCOPE"] = "In scope",
        ["OUT OF SCOPE"] = "Out of scope",
        ["ACCEPTANCE CRITERIA"] = "Acceptance criteria",
    };

    public static string Write(RepositoryFiles files, Ticket ticket, Setup setup) =>
        setup.UsesSkills
            ? Placeholder().Replace(
                files.ReadPrompt(FileName),
                match => Fill(match.Groups["name"].Value, ticket, setup))
            : $"{files.ReadPrompt("writer.md")}\n\n{ticket.Text}";

    public static string WriteFix(RepositoryFiles files, Setup setup, string findings)
    {
        string fix = ReviewPrompts.WriteFix(findings);
        return setup.UsesSkills ? $"{fix}\n\n{ReadReplyLine(files)}" : fix;
    }

    private static string ReadReplyLine(RepositoryFiles files) => files.ReadPrompt(FileName).Split('\n')[^1];

    private static string Fill(string name, Ticket ticket, Setup setup) => name switch
    {
        "KEY" => ticket.Name,
        "MODEL AND LEVEL" => $"{setup.Writer.Name}, {setup.Writer.Level}",
        _ => ReadSection(ticket, Sections[name]),
    };

    private static string ReadSection(Ticket ticket, string heading)
    {
        string[] lines = ticket.Text.ReplaceLineEndings("\n").Split('\n');
        IEnumerable<string> section = lines
            .SkipWhile(line => line.TrimEnd() != $"## {heading}")
            .Skip(1)
            .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal));
        string text = string.Join('\n', section).Trim();
        return text.Length > 0
            ? text
            : throw new InvalidOperationException($"The ticket {ticket.Name} has no text under \"{heading}\".");
    }

    [GeneratedRegex("<(?<name>KEY|MODEL AND LEVEL|STORY|IN SCOPE|OUT OF SCOPE|ACCEPTANCE CRITERIA)>")]
    private static partial Regex Placeholder();
}
