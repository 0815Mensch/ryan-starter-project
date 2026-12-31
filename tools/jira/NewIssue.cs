using System.Text.RegularExpressions;

namespace Tools;

internal sealed partial record NewIssue(
    string Project,
    IssueType Type,
    string Summary,
    AdfNode Description,
    IssueOptions Options)
{
    private const string ParentOption = "--parent";
    private const string LabelOption = "--label";
    private const string AssigneeOption = "--assignee";

    public static NewIssue Read(string project, string type, string file, IReadOnlyList<string> options)
    {
        if (!ProjectKey().IsMatch(project))
        {
            throw TicketFile.Refuse($"{project} is not a project key like ABC.");
        }

        IssueType issueType = ReadType(type);
        IssueOptions issueOptions = ReadOptions(options);
        TicketFile ticket = TicketFile.Read(file);
        return ticket is { Summary: string summary, Description: AdfNode description }
            ? new NewIssue(project, issueType, summary, description, issueOptions)
            : throw TicketFile.Refuse($"{file} needs a Summary: line and a description.");
    }

    private static IssueType ReadType(string entered) => Enum.GetValues<IssueType>()
        .Where(type => type.ToString().Equals(entered, StringComparison.OrdinalIgnoreCase))
        .Select(type => (IssueType?)type)
        .FirstOrDefault()
        ?? throw TicketFile.Refuse($"{entered} is not a type: give Story, Bug or Epic.");

    private static IssueOptions ReadOptions(IReadOnlyList<string> options)
    {
        IssueOptions read = new IssueOptions();
        for (int at = 0; at < options.Count; at += 2)
        {
            read = (options[at], options.ElementAtOrDefault(at + 1)) switch
            {
                (ParentOption, string key) when read.Parent is null => read with { Parent = Jira.ReadKey(key) },
                (LabelOption, string label) when read.Label is null && !string.IsNullOrWhiteSpace(label) =>
                    read with { Label = label },
                (AssigneeOption, string person) when read.Assignee is null && !string.IsNullOrWhiteSpace(person) =>
                    read with { Assignee = person },
                _ => throw TicketFile.Refuse(
                    $"Wrong option {options[at]}: give {ParentOption} <key>, {LabelOption} <label>"
                    + $" and {AssigneeOption} <person> once at most."),
            };
        }

        return read;
    }

    [GeneratedRegex(@"^[A-Z][A-Z0-9_]*\z")]
    private static partial Regex ProjectKey();
}

internal sealed record IssueOptions(string? Parent = null, string? Label = null, string? Assignee = null);

internal enum IssueType
{
    Story,
    Bug,
    Epic,
}
