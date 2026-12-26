using System.Text;

namespace Starter.Tests;

public sealed class JiraSettingsTests : IDisposable
{
    private const string Email = "cook@menu.example";

    private const string Token = "secret-recipe";

    private const string SearchPath = "/rest/api/3/search/jql?jql=soup&maxResults=50&fields=summary,status";

    private const string OneIssue =
        """{"issues":[{"key":"ABC-1","fields":{"summary":"Add soup","status":{"name":"Done"}}}]}""";

    private readonly MockServer _jira = new MockServer();

    public JiraSettingsTests() => _jira.Start();

    public void Dispose() => _jira.Dispose();

    [Theory]
    [InlineData(null, "JIRA_SITE_URL is missing.")]
    [InlineData("", "JIRA_SITE_URL is missing.")]
    [InlineData("menu.example", "JIRA_SITE_URL is not an https address.")]
    [InlineData("http://menu.example", "JIRA_SITE_URL is not an https address.")]
    [InlineData("ftp://127.0.0.1", "JIRA_SITE_URL is not an https address.")]
    public void Assert_a_missing_or_unsafe_address_is_refused(string? site, string expected)
    {
        ProgramRun run = JiraScript.Run(new JiraSettings(site), "search", "soup");

        Assert.Equal($"{expected}\n", run.Output);
        Assert.Equal(2, run.ExitCode);
    }

    [Theory]
    [InlineData(Email, null, "JIRA_API_TOKEN is missing.")]
    [InlineData(null, Token, "JIRA_EMAIL is missing.")]
    [InlineData("", Token, "JIRA_EMAIL is missing.")]
    public void Assert_half_a_login_is_refused_before_anything_is_sent(string? email, string? token, string expected)
    {
        ProgramRun run = JiraScript.Run(new JiraSettings(_jira.Address, email, token), "search", "soup");

        Assert.Equal($"{expected}\n", run.Output);
        Assert.Equal(2, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }

    [Fact]
    public void Assert_every_request_carries_the_login()
    {
        _jira.Answer($"GET {SearchPath}", status: 200, """{"issues":[]}""");

        JiraScript.Run(new JiraSettings(_jira.Address, Email, Token), "search", "soup");

        string login = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Email}:{Token}"));
        Assert.Equal(2, _jira.Requests.Count);
        Assert.All(_jira.Requests, request => Assert.Equal($"Basic {login}", request.Authorization));
    }

    [Fact]
    public void Assert_no_login_is_sent_without_one()
    {
        _jira.Answer($"GET {SearchPath}", status: 200, OneIssue);

        ProgramRun run = JiraScript.Run(new JiraSettings(_jira.Address), "search", "soup");

        Assert.Null(Assert.Single(_jira.Requests).Authorization);
        Assert.Equal(0, run.ExitCode);
    }

    [Theory]
    [InlineData("/ex/jira/kitchen")]
    [InlineData("/ex/jira/kitchen/")]
    public void Assert_requests_go_below_the_path_of_the_address(string path)
    {
        _jira.Answer($"GET /ex/jira/kitchen{SearchPath}", status: 200, OneIssue);

        ProgramRun run = JiraScript.Run(new JiraSettings(_jira.Address + path), "search", "soup");

        Assert.Equal("ABC-1 [Done] Add soup\n", run.Output);
    }

    [Fact]
    public void Assert_a_login_for_this_computer_does_not_pass_the_network_proxy()
    {
        using MockServer proxy = new MockServer();
        proxy.Start();
        _jira.Answer($"GET {SearchPath}", status: 200, OneIssue);

        JiraScript.Run(new JiraSettings(_jira.Address, Email, Token, proxy.Address), "search", "soup");

        Assert.Single(_jira.Requests);
        Assert.Empty(proxy.Requests);
    }

    [Theory]
    [InlineData]
    [InlineData("search")]
    [InlineData("search", "soup", "pie")]
    [InlineData("cook", "soup")]
    public void Assert_wrong_usage_is_refused_before_anything_is_sent(params string[] arguments)
    {
        ProgramRun run = JiraScript.Run(new JiraSettings(_jira.Address), arguments);

        Assert.StartsWith("Wrong command or arguments. Usage: ", run.Output);
        Assert.Equal(1, run.Output.Count(character => character == '\n'));
        Assert.Equal(2, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }
}
