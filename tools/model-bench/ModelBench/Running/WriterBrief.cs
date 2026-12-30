using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static partial class WriterBrief
{
    public const string FileName = "writer-skills.md";

    public const string NothingMissing = "There is no pull request and no CI here: neither is missing.";

    private static readonly string KindNames =
        string.Join(", ", Enum.GetValues<ReviewKind>().Select(kind => $"`{ReplyLine.NameOf(kind)}`"));

    private static readonly Dictionary<string, string> Sections = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["STORY"] = "Story",
        ["IN SCOPE"] = "In scope",
        ["OUT OF SCOPE"] = "Out of scope",
        ["ACCEPTANCE CRITERIA"] = "Acceptance criteria",
    };

    private static readonly Dictionary<ReviewMethod, string> Reviews = new Dictionary<ReviewMethod, string>
    {
        [ReviewMethod.Handoff] =
            "Another session makes them, not you: start no reviewer and no subagent, whatever a skill says, and do "
            + "not reply `BLOCKED` for the lack of one. Where a skill asks for a review, commit what you have, note "
            + "what comes next in `../tmp/next.md` (not in this folder: the final review finds no `work/` folder), and "
            + $"end with the line `REVIEW <kind>; <spec path>; <range>`. The kind is one of {KindNames}. "
            + "The spec's path starts in this folder. The range is the git range, for a plan review the plan's path "
            + "and for a spec review `none`. Write no space inside a path or range. The reviewer gets only this line "
            + "and your files. Then a fresh session goes on with your work and gets the findings.",
        [ReviewMethod.Continuous] =
            "Every subagent here already runs on this model and level, whatever a skill or an agent file names, so "
            + "name neither when you start one. Run the reviews as `reviewing-work` says, with review subagents, "
            + "`../tmp/push.txt` as the file for `Push output:`, and end each reviewer's prompt with "
            + $"\"{NothingMissing}\"",
    };

    private static readonly Dictionary<ReviewMethod, string> Replies = new Dictionary<ReviewMethod, string>
    {
        [ReviewMethod.Handoff] =
            "`READY`, `BLOCKED <what you need>`, or `REVIEW <kind>; <spec path>; <range>` when a review is due",
        [ReviewMethod.Continuous] = "`READY`, or `BLOCKED <what you need>`",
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
        return setup.UsesSkills ? $"{fix}\n\n{ReadReplyLine(files, setup)}" : fix;
    }

    private static string ReadReplyLine(RepositoryFiles files, Setup setup) =>
        Placeholder().Replace(files.ReadPrompt(FileName).Split('\n')[^1], Replies[setup.Method]);

    private static string Fill(string name, Ticket ticket, Setup setup) => name switch
    {
        "KEY" => ticket.Name,
        "MODEL AND LEVEL" => $"{setup.ModelOf(Role.Reviewer).Name}, {setup.ModelOf(Role.Reviewer).Level}",
        "WHO REVIEWS" => Reviews[setup.Method],
        "REPLY" => Replies[setup.Method],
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

    [GeneratedRegex("<(?<name>KEY|MODEL AND LEVEL|WHO REVIEWS|REPLY|STORY|IN SCOPE|OUT OF SCOPE|ACCEPTANCE CRITERIA)>")]
    private static partial Regex Placeholder();
}
