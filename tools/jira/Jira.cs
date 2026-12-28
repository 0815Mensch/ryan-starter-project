#:property PublishAot=false
#:property RestoreLockedMode=true
#:property ToolHash=61be3cd389eb
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Tools;

internal static partial class Jira
{
    private const string SiteVariable = "JIRA_SITE_URL";
    private const string EmailVariable = "JIRA_EMAIL";
    private const string TokenVariable = "JIRA_API_TOKEN";
    private const string Usage =
        "Wrong command or arguments. Usage: search <jql> | move <key> <status> | comment <key> <file>"
        + " | assign <key> <person>";
    private const string SentenceMarks = ".,;:!?'";
    private const int MostIssues = 50;
    private const int MostAssignable = 1000;
    private const int FormatVersion = 1;

    private static readonly UTF8Encoding StrictUtf8 =
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    private static readonly Dictionary<char, char> OpeningBrackets =
        new Dictionary<char, char> { [')'] = '(', [']'] = '[', ['}'] = '{' };

    public static async Task<int> Main(string[] arguments)
    {
        try
        {
            PrintLinesWithoutControlCharacters(await RunAsync(arguments));
            return (int)ExitCode.Done;
        }
        catch (ProblemException problem)
        {
            PrintLinesWithoutControlCharacters([problem.Message]);
            return (int)problem.ExitCode;
        }
    }

    private static void PrintLinesWithoutControlCharacters(IReadOnlyList<string> lines)
    {
        foreach (string line in lines)
        {
            string printable = string.Concat(line.ReplaceLineEndings(" ").EnumerateRunes().Where(IsPrintable));
            Console.Write(printable + "\n");
        }
    }

    private static bool IsPrintable(Rune character) => Rune.GetUnicodeCategory(character) is not
        (UnicodeCategory.Control
        or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator
        or UnicodeCategory.ParagraphSeparator);

    private static Task<IReadOnlyList<string>> RunAsync(string[] arguments) => arguments switch
    {
        ["search", string query] => SearchAsync(query),
        ["move", string key, string status] => MoveAsync(ReadKey(key), status),
        ["assign", string key, string person] when person.Trim().Length > 0 => AssignAsync(ReadKey(key), person),
        ["comment", string key, string file] => CommentAsync(ReadKey(key), ReadLines(file)),
        _ => throw new ProblemException(ExitCode.WrongUsage, Usage),
    };

    private static async Task<IReadOnlyList<string>> SearchAsync(string query)
    {
        using JiraSite site = Connect();
        SearchPage page = await site.GetAsync<SearchPage>(
            $"search/jql?jql={Uri.EscapeDataString(query)}&maxResults={MostIssues}&fields=summary,status");
        if (page is { Issues: [], NextPageToken: null })
        {
            await site.ThrowIfLoginIsRefusedAsync();
            return ["No issue found."];
        }

        IEnumerable<string> lines =
            page.Issues.Select(issue => $"{issue.Key} [{issue.Fields.Status.Name}] {issue.Fields.Summary}");
        string[] moreNote = page.NextPageToken is null ? [] : ["There are more: narrow the search."];
        return [.. lines, .. moreNote];
    }

    private static string ReadKey(string entered) => IssueKey().IsMatch(entered)
        ? entered
        : throw new ProblemException(ExitCode.WrongUsage, $"{entered} is not an issue key like ABC-12.");

    private static async Task<IReadOnlyList<string>> MoveAsync(string key, string status)
    {
        using JiraSite site = Connect();
        MovableIssue issue = await site.GetAsync<MovableIssue>($"issue/{key}?fields=status&expand=transitions");
        string oldStatus = issue.Fields.Status.Name;
        if (IsWanted(issue.Fields.Status))
        {
            return [$"{key} is already {oldStatus}."];
        }

        IEnumerable<string> statuses = issue.Transitions.Select(transition => transition.To.Name).Distinct();
        Transition transition = issue.Transitions
            .Where(candidate => IsWanted(candidate.To))
            .Select(candidate => (Transition?)candidate)
            .FirstOrDefault()
            ?? throw new ProblemException(
                ExitCode.Refused,
                $"{key} cannot go from {oldStatus} to \"{status}\"."
                + $" It can go to: {string.Join(", ", statuses.DefaultIfEmpty("nothing"))}");
        await site.PostAsync($"issue/{key}/transitions", new { transition = new { id = transition.Id } });
        return [$"{key} {oldStatus} -> {transition.To.Name}"];

        bool IsWanted(Status other) => other.Name.Equals(status, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<IReadOnlyList<string>> AssignAsync(string key, string person)
    {
        using JiraSite site = Connect();
        AssignableUser user = await FindAssignableAsync(site, key, person);
        await site.PutAsync($"issue/{key}/assignee", new { accountId = user.AccountId });
        return [$"{key} assigned to {user.DisplayName}."];
    }

    private static async Task<AssignableUser> FindAssignableAsync(JiraSite site, string key, string person)
    {
        List<AssignableUser> named = await LookUpAsync(site, key, Lookup.ByName, person);
        List<AssignableUser> matches = named
            .Where(user => string.Equals(user.DisplayName, person, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matches.Count == 0)
        {
            List<AssignableUser> byId = await LookUpAsync(site, key, Lookup.ByAccountId, person);
            matches = byId.Where(user => user.AccountId == person).ToList();
        }

        string ids = string.Join(", ", matches.Select(user => user.AccountId));
        return matches switch
        {
            [AssignableUser only] => only,
            [] => throw await CheckLoginAndDescribeNoMatchAsync(site, key, person),
            _ => throw new ProblemException(
                ExitCode.Refused,
                $"\"{person}\" is the name of {matches.Count} users who can be assigned to {key}: "
                + $"account ids {ids}. Give one of them instead."),
        };
    }

    private static async Task<List<AssignableUser>> LookUpAsync(
        JiraSite site,
        string key,
        Lookup lookup,
        string value)
    {
        string parameter = lookup == Lookup.ByName ? "query" : "accountId";
        string path = $"user/assignable/search?issueKey={key}&maxResults={MostAssignable}";
        List<AssignableUser> users = await site.GetAsync<List<AssignableUser>>(
            $"{path}&{parameter}={Uri.EscapeDataString(value)}");
        if (users.Exists(IsIncomplete))
        {
            throw new ProblemException(ExitCode.Refused, "Jira's answer cannot be understood.");
        }

        return users.Count < MostAssignable
            ? users
            : throw new ProblemException(
                ExitCode.Refused,
                $"Too many users match \"{value}\" for {key} to decide: give the account id instead.");
    }

    private static bool IsIncomplete(AssignableUser? user) =>
        user is null || user.AccountId is null || user.DisplayName is null;

    private static async Task<ProblemException> CheckLoginAndDescribeNoMatchAsync(
        JiraSite site,
        string key,
        string person)
    {
        await site.ThrowIfLoginIsRefusedAsync();
        return new ProblemException(ExitCode.Refused, $"No user can be assigned to {key} as \"{person}\".");
    }

    private static List<string> ReadLines(string file)
    {
        try
        {
            List<string> lines = File.ReadAllLines(file, StrictUtf8).Where(line => line.Trim().Length > 0).ToList();
            return lines.Count > 0
                ? lines
                : throw new ProblemException(ExitCode.WrongUsage, $"{file} holds no text.");
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new ProblemException(ExitCode.WrongUsage, $"Cannot read {file}: {failure.Message}");
        }
    }

    private static async Task<IReadOnlyList<string>> CommentAsync(string key, List<string> lines)
    {
        using JiraSite site = Connect();
        Document body = new Document(lines.Select(line => new Paragraph(SplitIntoTextParts(line))).ToList());
        JiraSite.Read<AddedComment>(await site.PostAsync($"issue/{key}/comment", new { body }));
        return [$"{key} comment added."];
    }

    private static List<TextPart> SplitIntoTextParts(string line)
    {
        List<TextPart> parts = [];
        int partStart = 0;
        foreach (Match match in Address().Matches(line))
        {
            string address = CutEnd(match.Value);
            if (Uri.TryCreate(address, UriKind.Absolute, out _))
            {
                parts.Add(new TextPart(line[partStart..match.Index]));
                parts.Add(new TextPart(address, [new LinkMark(new LinkTarget(address))]));
                partStart = match.Index + address.Length;
            }
        }

        parts.Add(new TextPart(line[partStart..]));
        return parts.Where(part => part.Text.Length > 0).ToList();
    }

    private static string CutEnd(string address)
    {
        int length = address.Length;
        while (EndsOutsideAddress(address.AsSpan(0, length)))
        {
            length--;
        }

        return address[..length];
    }

    private static bool EndsOutsideAddress(ReadOnlySpan<char> text)
    {
        char end = text[^1];
        return OpeningBrackets.TryGetValue(end, out char opening)
            ? text.Count(opening) < text.Count(end)
            : SentenceMarks.Contains(end);
    }

    private static JiraSite Connect() => new JiraSite(ReadAddress(), ReadLogin());

    private static Uri ReadAddress()
    {
        string site = ReadVariable(SiteVariable);
        _ = Uri.TryCreate(site, UriKind.Absolute, out Uri? address);
        return (site, address) switch
        {
            ("", _) => throw new ProblemException(ExitCode.WrongUsage, $"{SiteVariable} is missing."),
            (_, { Scheme: "https" } or { Scheme: "http", IsLoopback: true }) => address,
            _ => throw new ProblemException(ExitCode.WrongUsage, $"{SiteVariable} is not an https address."),
        };
    }

    private static AuthenticationHeaderValue? ReadLogin()
    {
        string email = ReadVariable(EmailVariable);
        string token = ReadVariable(TokenVariable);
        return (email, token) switch
        {
            ("", "") => null,
            ("", _) => throw new ProblemException(ExitCode.WrongUsage, $"{EmailVariable} is missing."),
            (_, "") => throw new ProblemException(ExitCode.WrongUsage, $"{TokenVariable} is missing."),
            _ => new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{email}:{token}"))),
        };
    }

    private static string ReadVariable(string name) => Environment.GetEnvironmentVariable(name) ?? "";

    private sealed record SearchPage(IReadOnlyList<Issue> Issues, string? NextPageToken = null);

    [method: JsonConstructor]
    private readonly record struct Issue(string Key, IssueFields Fields);

    private sealed record IssueFields(string Summary, Status Status);

    private sealed record Status(string Name);

    private sealed record MovableIssue(MovableFields Fields, IReadOnlyList<Transition> Transitions);

    private sealed record MovableFields(Status Status);

    [method: JsonConstructor]
    private readonly record struct Transition(string Id, Status To);

    private sealed record Document(IReadOnlyList<Paragraph> Content, string Type = "doc", int Version = FormatVersion);

    private sealed record Paragraph(IReadOnlyList<TextPart> Content, string Type = "paragraph");

    private sealed record TextPart(string Text, IReadOnlyList<LinkMark>? Marks = null, string Type = "text");

    private sealed record LinkMark(LinkTarget Attrs, string Type = "link");

    private sealed record LinkTarget(string Href);

    private sealed record AddedComment(string Id);

    private sealed record AssignableUser(string? AccountId, string? DisplayName);

    private enum Lookup
    {
        ByName,
        ByAccountId,
    }

    [GeneratedRegex("""https?://[^\s<>"]+""", RegexOptions.IgnoreCase)]
    private static partial Regex Address();

    [GeneratedRegex(@"^[A-Z][A-Z0-9_]*-[0-9]+\z")]
    private static partial Regex IssueKey();
}
