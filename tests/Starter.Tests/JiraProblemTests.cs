using System.Net;

namespace Starter.Tests;

public sealed class JiraProblemTests : IDisposable
{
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
        _server.Answer(JiraScript.SoupSearch, HttpStatusCode.BadRequest, body);

        AssertProblem(RunSearch(_server.Address), $"Jira answered {(int)HttpStatusCode.BadRequest}: {expected}");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "<html>Broken oven</html>")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "")]
    [InlineData(HttpStatusCode.NotFound, "[]")]
    public void Assert_an_error_without_a_message_shows_its_number(HttpStatusCode status, string body)
    {
        _server.Answer(JiraScript.SoupSearch, status, body);

        AssertProblem(RunSearch(_server.Address), $"Jira answered {status:D}.");
    }

    [Theory]
    [InlineData("<html>Welcome</html>")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"issues":null}""")]
    [InlineData("""{"issues":[null]}""")]
    [InlineData("""{"issues":[{}]}""")]
    [InlineData("""{"issues":[{"key":"ABC-1","fields":{"summary":"Add soup"}}]}""")]
    public void Assert_an_answer_of_another_shape_is_a_problem(string body)
    {
        _server.Answer(JiraScript.SoupSearch, HttpStatusCode.OK, body);

        AssertProblem(RunSearch(_server.Address), "Jira's answer cannot be understood.");
    }

    [Fact]
    public void Assert_a_redirect_is_not_followed()
    {
        using MockServer other = new MockServer();
        other.Start();
        _server.Answer(JiraScript.SoupSearch, HttpStatusCode.Found, "", location: $"{other.Address}/soup");

        AssertProblem(RunSearch(_server.Address), $"Jira answered {(int)HttpStatusCode.Found}.");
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
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "The network does not allow menu.example: save a network secret for it.")]
    [InlineData(HttpStatusCode.BadGateway, "The proxy did not connect to menu.example (its answer: 502).")]
    public void Assert_a_proxy_that_refuses_is_a_problem_without_its_password(HttpStatusCode status, string expected)
    {
        _server.Answer("CONNECT menu.example:443", status, "");

        ProgramRun run = RunSearch(
            site: "https://menu.example",
            proxy: BuildProxyAddress(user: "cook", password: ProxyPassword));

        AssertProblem(run, expected);
        Assert.DoesNotContain(ProxyPassword, run.Output + run.Errors);
    }

    [Fact]
    public void Assert_a_proxy_that_gives_no_answer_is_a_problem()
    {
        string proxyWithoutIpv6 = BuildProxyAddress(scheme: "socks4");

        ProgramRun run = RunSearch(site: "https://[2001:db8::1]", proxy: proxyWithoutIpv6);

        AssertProblem(run, "The proxy did not connect to [2001:db8::1] (its answer: none).");
    }

    private static ProgramRun RunSearch(string site, string? proxy = null) =>
        JiraScript.SearchForSoup(
            new JiraSettings(Site: site, Email: JiraScript.Email, Token: JiraScript.Token, Proxy: proxy));

    private string BuildProxyAddress(string scheme = "http", string user = "", string password = "") =>
        new UriBuilder(_server.Address) { Scheme = scheme, UserName = user, Password = password }.Uri.AbsoluteUri;

    private static void AssertProblem(ProgramRun run, string expected)
    {
        Assert.Equal($"{expected}\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(JiraScript.Token, run.Errors);
        Assert.DoesNotContain(JiraScript.EncodedLogin, run.Errors);
    }
}
