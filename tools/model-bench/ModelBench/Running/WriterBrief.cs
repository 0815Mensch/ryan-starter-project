using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static partial class WriterBrief
{
    public const string FileName = "writer-skills.md";

    public const string SpecFileName = "spec-writer.md";

    public const string NothingMissing = "There is no pull request and no CI here: neither is missing.";

    public const string SpecApproved = "The spec is approved.";

    public const string PlanLeftOut = "The spec leaves out Plan on purpose.";

    private const string ShellNote =
        "Your shell may refuse commands that the skills ask for. Do this instead:\n\n"
        + "- `{ ... }`, `;`, `$(...)` or a redirect to a file: give each command alone, and write what a file has "
        + "to hold with your Write tool. So push with `git push -u origin <branch>`, then run `git rev-parse "
        + "<branch> origin/main`, and write the output of both and whether the push passed to `../tmp/push.txt`.\n"
        + "- A command in the background: run it in the foreground, a push, build, test or check with a `timeout` "
        + "of 600000.\n"
        + "- `./install.sh`, `gh` and `tools/pr-status`: leave them out. The pre-push hook is installed, and there "
        + "is no pull request.\n"
        + "- A worktree that is made for a subagent (`isolation`): make one yourself with `git worktree add "
        + "../tmp/<name>`.\n\n";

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

    public static string Write(RepositoryFiles files, Ticket ticket, Setup setup, BuildPlace place) =>
        setup.UsesSkills
            ? FillIn(files.ReadPrompt(FileName), ticket, setup, place)
            : $"{files.ReadPrompt("writer.md")}\n\n{ticket.Text.TrimEnd()}\n\n{ticket.SpecText}";

    public static string WriteSpec(RepositoryFiles files, Ticket ticket, Setup setup, BuildPlace place) =>
        FillIn(files.ReadPrompt(SpecFileName), ticket, setup, place);

    public static string NameTicketFile(Ticket ticket) => $"specs/{ticket.Name}/ticket.md";

    public static string NameTicketLine(Ticket ticket) =>
        $"The spec was written from the ticket in {NameTicketFile(ticket)}.";

    public static string WriteFix(RepositoryFiles files, Setup setup, ReviewVerdict verdict, string findings)
    {
        string fix = ReviewPrompts.WriteFix(verdict, findings);
        return setup.UsesSkills ? $"{fix}\n\n{ReadReplyLine(files, setup)}" : fix;
    }

    private static string ReadReplyLine(RepositoryFiles files, Setup setup) =>
        Placeholder().Replace(files.ReadPrompt(FileName).Split('\n')[^1], Replies[setup.Method]);

    private static string FillIn(string template, Ticket ticket, Setup setup, BuildPlace place) =>
        Placeholder().Replace(template, match => Fill(match.Groups["name"].Value, ticket, setup, place));

    private static string AskForTheSpecLines(Ticket ticket, ReviewMethod method) =>
        method == ReviewMethod.Continuous
            ? $" Each spec reviewer's prompt also has the lines `{NameTicketLine(ticket)}` and `{PlanLeftOut}`"
            : "";

    private static string AskForTheApprovalLine(ReviewMethod method) =>
        method == ReviewMethod.Continuous ? $" Each reviewer's prompt also has the line `{SpecApproved}`" : "";

    private static string Fill(string name, Ticket ticket, Setup setup, BuildPlace place) =>
        name switch
        {
            "SHELL NOTE" => IsUnderShellList(setup, place) ? ShellNote : "",
            "KEY" => ticket.Name,
            "MODEL AND LEVEL" => $"{setup.ModelOf(Role.Reviewer).Name}, {setup.ModelOf(Role.Reviewer).Level}",
            "WHO REVIEWS" => Reviews[setup.Method],
            "REPLY" => Replies[setup.Method],
            "TICKET LINE" => AskForTheSpecLines(ticket, setup.Method),
            "APPROVAL LINE" => AskForTheApprovalLine(setup.Method),
            _ => ReadSection(ticket, Sections[name]),
        };

    private static bool IsUnderShellList(Setup setup, BuildPlace place) =>
        !setup.Writer.IsLocal && place != BuildPlace.Bubblewrap;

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

    [GeneratedRegex(
        "<(?<name>SHELL NOTE|KEY|MODEL AND LEVEL|WHO REVIEWS|TICKET LINE|APPROVAL LINE|REPLY|STORY|IN SCOPE"
        + "|OUT OF SCOPE|ACCEPTANCE CRITERIA)>")]
    private static partial Regex Placeholder();
}
