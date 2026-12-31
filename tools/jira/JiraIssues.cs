using System.Text.Json.Serialization;

namespace Tools;

internal static class JiraIssues
{
    private const int MostComments = 100;
    private const string Indent = "  ";

    public static async Task<IReadOnlyList<string>> ReadAsync(Func<JiraSite> connect, string key)
    {
        using JiraSite site = connect();
        ShownIssue issue = await site.GetAsync<ShownIssue>(
            $"issue/{key}?fields=issuetype,status,assignee,summary,description");
        CommentPage page = await site.GetAsync<CommentPage>(
            $"issue/{key}/comment?orderBy=-created&maxResults={MostComments}");
        return [.. DescribeIssue(key, issue.Fields), .. DescribeComments(page)];
    }

    public static async Task<IReadOnlyList<string>> CreateAsync(Func<JiraSite> connect, NewIssue issue)
    {
        using JiraSite site = connect();
        AccountReference? assignee = issue.Options.Assignee is string person
            ? await FindNewAssigneeAsync(site, issue.Project, person)
            : null;
        NewFields fields = new NewFields(
            new KeyReference(issue.Project),
            new Named(issue.Type.ToString()),
            issue.Summary,
            issue.Description,
            Parent: issue.Options.Parent is string parent ? new KeyReference(parent) : null,
            Labels: issue.Options.Label is string label ? [label] : null,
            Assignee: assignee);
        CreatedIssue created = JiraSite.Read<CreatedIssue>(await site.PostAsync("issue", new { fields }));
        return [$"{created.Key} created."];
    }

    private static async Task<AccountReference> FindNewAssigneeAsync(JiraSite site, string project, string person)
    {
        Jira.AssignScope scope = new Jira.AssignScope("project", project);
        return new AccountReference((await Jira.FindAssignableAsync(site, scope, person)).AccountId);
    }

    public static async Task<IReadOnlyList<string>> EditAsync(Func<JiraSite> connect, string key, TicketFile ticket)
    {
        using JiraSite site = connect();
        if (ticket.Description is not null)
        {
            await ThrowIfDescriptionWouldBeLostAsync(site, key);
        }

        var fields = new { summary = ticket.Summary, description = ticket.Description };
        await site.PutAsync($"issue/{key}", new { fields });
        string changed = ticket switch
        {
            { Summary: null } => "description",
            { Description: null } => "summary",
            _ => "summary and description",
        };
        return [$"{key} {changed} changed."];
    }

    private static async Task ThrowIfDescriptionWouldBeLostAsync(JiraSite site, string key)
    {
        DescribedIssue issue = await site.GetAsync<DescribedIssue>($"issue/{key}?fields=description");
        if (issue.Fields.Description is AdfNode current && JiraRoundTrip.FindFirstLineLost(current) is string line)
        {
            throw new ProblemException(
                ExitCode.Refused,
                $"{key}'s description cannot be written back unchanged, from \"{line}\" on: "
                + "change it in Jira or with the tracker's own tools.");
        }
    }

    private static List<string> DescribeIssue(string key, ShownFields fields)
    {
        List<string> description = fields.Description?.Content is [_, ..] blocks
            ? ["Description:", .. RenderIndented(blocks)]
            : ["Description: none"];
        return
        [
            $"{key} {fields.Issuetype.Name} [{fields.Status.Name}]",
            $"Assignee: {fields.Assignee?.DisplayName ?? "nobody"}",
            $"Summary: {fields.Summary}",
            .. description,
        ];
    }

    private static List<string> DescribeComments(CommentPage page)
    {
        if (page.Comments.Count == 0)
        {
            return ["Comments: none"];
        }

        int older = page.Total - page.Comments.Count;
        string[] olderNote = older > 0 ? [$"Older comments not shown: {older}."] : [];
        return ["Comments:", .. olderNote, .. page.Comments.Reverse().SelectMany(DescribeComment)];
    }

    private static List<string> DescribeComment(ShownComment comment) =>
    [
        $"--- {comment.Author.DisplayName}, {comment.Created}",
        .. RenderIndented(comment.Body.Content ?? []),
    ];

    private static IEnumerable<string> RenderIndented(IReadOnlyList<AdfNode> blocks) =>
        JiraText.Render(blocks).Select(line => Indent + line);

    private sealed record ShownIssue(ShownFields Fields);

    private sealed record ShownFields(
        Named Issuetype,
        Named Status,
        string Summary,
        Person? Assignee = null,
        AdfNode? Description = null);

    private sealed record CommentPage(int Total, IReadOnlyList<ShownComment> Comments);

    [method: JsonConstructor]
    private readonly record struct ShownComment(Person Author, string Created, AdfNode Body);

    private sealed record Person(string DisplayName);

    private sealed record Named(string Name);

    private sealed record KeyReference(string Key);

    private sealed record NewFields(
        KeyReference Project,
        Named Issuetype,
        string Summary,
        AdfNode Description,
        KeyReference? Parent,
        IReadOnlyList<string>? Labels,
        AccountReference? Assignee);

    private sealed record AccountReference(string AccountId);

    private sealed record CreatedIssue(string Key);

    private sealed record DescribedIssue(DescribedFields Fields);

    private sealed record DescribedFields(AdfNode? Description = null);
}
