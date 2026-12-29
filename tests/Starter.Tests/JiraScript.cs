using System.Diagnostics;
using System.Text;

namespace Starter.Tests;

internal static class JiraScript
{
    public const string SoupSearchPath =
        "/rest/api/3/search/jql?jql=soup&maxResults=50&fields=summary,status";

    public const string SoupSearch = $"GET {SoupSearchPath}";

    public const string Myself = "GET /rest/api/3/myself";

    public const string LoginProblem = "The login for 127.0.0.1 is missing or refused.\n";

    public const string Email = "cook@menu.example";

    public const string Token = "secret-recipe";

    public static readonly string EncodedLogin = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Email}:{Token}"));

    private static readonly string[] ProxyVariables = ["http_proxy", "https_proxy", "all_proxy", "no_proxy"];

    public static ProgramRun SearchForSoup(JiraSettings settings) => Run(settings, "search", "soup");

    public static ProgramRun Run(JiraSettings settings, params string[] arguments)
    {
        ProcessStartInfo start = ToolLauncher.PrepareStart(
            toolFile: Path.Combine("jira", "Jira.cs"),
            workingFolder: Repository.FindRoot(),
            arguments);
        foreach (string variable in ProxyVariables)
        {
            start.Environment.Remove(variable);
            start.Environment.Remove(variable.ToUpperInvariant());
        }

        SetOrRemove(start, "http_proxy", settings.Proxy);
        SetOrRemove(start, "https_proxy", settings.Proxy);
        SetOrRemove(start, "JIRA_SITE_URL", settings.Site);
        SetOrRemove(start, "JIRA_EMAIL", settings.Email);
        SetOrRemove(start, "JIRA_API_TOKEN", settings.Token);
        SetOrRemove(start, "JIRA_SECONDS_TO_ANSWER", settings.SecondsToAnswer);
        return ProgramRun.Start(start);
    }

    private static void SetOrRemove(ProcessStartInfo start, string variable, string? text)
    {
        start.Environment.Remove(variable);
        if (text is not null)
        {
            start.Environment[variable] = text;
        }
    }
}

internal sealed record JiraSettings(
    string? Site,
    string? Email = null,
    string? Token = null,
    string? Proxy = null,
    string? SecondsToAnswer = null);

internal enum JiraExitCode
{
    Done = 0,
    Refused = 1,
    WrongUsage = 2,
}
