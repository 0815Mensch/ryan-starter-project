using System.Text;

namespace Starter.Tests;

public sealed class JiraProblemTests : IDisposable
{
    private const string Search = "GET /rest/api/3/search/jql?jql=soup&maxResults=50&fields=summary,status";

    private const string Email = "cook@menu.example";

    private const string Token = "secret-recipe";

    private const string ProxyPassword = "pepper";

    private readonly MockServer _server = new MockServer();

    public JiraProblemTests() => _server.Start();

    public void Dispose() => _server.Dispose();

    [Theory]
    [InlineData("""{"errorMessages":["No such soup.","No such pie."],"errors":{}}""", "No such soup. No such pie.")]
    [InlineData("""{"errorMessages":[],"errors":{"jql":"Too long."}}""", "Too long.")]
    [InlineData("""{"code":400,"message":"Bad \u001brequest"}""", "Bad request")]
    public void Assert_an_error_shows_the_message_of_jira(string body, string expected)
    {
        _server.Answer(Search, status: 400, body);

        AssertProblem(RunSearch(_server.Address), $"Jira answered 400: {expected}");
    }

    [Theory]
    [InlineData(500, "<html>Broken oven</html>")]
    [InlineData(503, "")]
    [InlineData(404, "[]")]
    public void Assert_an_error_without_a_message_shows_its_number(int status, string body)
    {
        _server.Answer(Search, status, body);

        AssertProblem(RunSearch(_server.Address), $"Jira answered {status}.");
    }

    [Theory]
    [InlineData("<html>Welcome</html>")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"issues":null}""")]
    [InlineData("""{"issues":[{"key":"ABC-1","fields":{"summary":"Add soup"}}]}""")]
    public void Assert_an_answer_of_another_shape_is_a_problem(string body)
    {
        _server.Answer(Search, status: 200, body);

        AssertProblem(RunSearch(_server.Address), "Jira's answer cannot be understood.");
    }

    [Fact]
    public void Assert_a_redirect_is_not_followed()
    {
        using MockServer other = new MockServer();
        other.Start();
        _server.Answer(Search, status: 302, "", location: $"{other.Address}/soup");

        AssertProblem(RunSearch(_server.Address), "Jira answered 302.");
        Assert.Empty(other.Requests);
    }

    [Fact]
    public void Assert_no_connection_is_a_problem()
    {
        MockServer closed = new MockServer();
        closed.Start();
        string address = closed.Address;
        closed.Dispose();

        ProgramRun run = RunSearch(address);

        Assert.Matches("^Cannot reach 127.0.0.1: .+\n$", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Theory]
    [InlineData(403, "The network does not allow menu.example: save a network secret for it.")]
    [InlineData(502, "The proxy did not connect to menu.example. It answered 502.")]
    public void Assert_a_proxy_that_refuses_is_a_problem_without_its_password(int status, string expected)
    {
        _server.Answer("CONNECT menu.example:443", status, "");

        ProgramRun run = RunSearch("https://menu.example", _server.Address.Replace("//", $"//cook:{ProxyPassword}@"));

        AssertProblem(run, expected);
        Assert.DoesNotContain(ProxyPassword, run.Output + run.Errors);
    }

    private static ProgramRun RunSearch(string site, string? proxy = null) =>
        JiraScript.Run(new JiraSettings(site, Email, Token, proxy), "search", "soup");

    private static void AssertProblem(ProgramRun run, string expected)
    {
        Assert.Equal($"{expected}\n", run.Output);
        Assert.Equal(1, run.ExitCode);
        Assert.DoesNotContain(Token, run.Errors);
        Assert.DoesNotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Email}:{Token}")), run.Errors);
    }
}
