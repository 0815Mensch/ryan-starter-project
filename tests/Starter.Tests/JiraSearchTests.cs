using System.Net;

namespace Starter.Tests;

public sealed class JiraSearchTests : IDisposable
{
    private const string Query = "text ~ \"a&b\"";

    private const string Search =
        "GET /rest/api/3/search/jql?jql=text%20~%20%22a%26b%22&maxResults=50&fields=summary,status";

    private const string Soup =
        """{"key":"ABC-12","fields":{"summary":"Add soup","status":{"name":"In Progress"}}}""";

    private const string Pie = """{"key":"ABC-3","fields":{"summary":"Add pie","status":{"name":"Done"}}}""";

    private readonly MockServer _jira = new MockServer();

    public JiraSearchTests() => _jira.Start();

    public void Dispose() => _jira.Dispose();

    [Fact]
    public void Assert_each_issue_is_one_line_in_the_order_of_jira()
    {
        _jira.Answer(Search, HttpStatusCode.OK, $$"""{"issues":[{{Soup}},{{Pie}}],"isLast":true}""");

        ProgramRun run = RunSearch();

        Assert.Equal("ABC-12 [In Progress] Add soup\nABC-3 [Done] Add pie\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
    }

    [Fact]
    public void Assert_one_more_line_says_that_jira_has_more_issues()
    {
        _jira.Answer(Search, HttpStatusCode.OK, $$"""{"issues":[{{Soup}}],"nextPageToken":"dessert"}""");

        ProgramRun run = RunSearch();

        Assert.Equal("ABC-12 [In Progress] Add soup\nThere are more: narrow the search.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
    }

    [Fact]
    public void Assert_a_search_without_a_result_says_so()
    {
        _jira.Answer(Search, HttpStatusCode.OK, """{"issues":[]}""");
        _jira.Answer(JiraScript.Myself, HttpStatusCode.OK, "{}");

        ProgramRun run = RunSearch();

        Assert.Equal("No issue found.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"issues":[]}""")]
    [InlineData(HttpStatusCode.BadRequest, """{"errorMessages":["The field does not exist."]}""")]
    [InlineData(HttpStatusCode.NotFound, "")]
    public void Assert_a_refused_login_is_the_only_reason_given(HttpStatusCode status, string body)
    {
        _jira.Answer(Search, status, body);
        _jira.Answer(JiraScript.Myself, HttpStatusCode.Unauthorized, "");

        ProgramRun run = RunSearch();

        Assert.Equal(JiraScript.LoginProblem, run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Fact]
    public void Assert_a_login_refused_at_once_is_not_asked_for_again()
    {
        _jira.Answer(Search, HttpStatusCode.Unauthorized, """{"message":"Unauthorized"}""");

        ProgramRun run = RunSearch();

        Assert.Equal(JiraScript.LoginProblem, run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.Single(_jira.Requests);
    }

    [Fact]
    public void Assert_control_characters_from_jira_are_not_printed()
    {
        const string soup =
            """{"key":"A-1","fields":{"summary":"\u001b[31mHot\r\nsoup\u0007\udb40\udc41","status":{"name":"Done"}}}""";
        _jira.Answer(Search, HttpStatusCode.OK, $$"""{"issues":[{{soup}}]}""");

        ProgramRun run = RunSearch();

        Assert.Equal("A-1 [Done] [31mHot soup\n", run.Output);
    }

    private ProgramRun RunSearch() => JiraScript.Run(new JiraSettings(_jira.Address), "search", Query);
}
