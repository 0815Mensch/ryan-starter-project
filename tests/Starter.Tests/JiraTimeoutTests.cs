namespace Starter.Tests;

public sealed class JiraTimeoutTests : IDisposable
{
    private readonly MockServer _jira = new MockServer();

    public JiraTimeoutTests() => _jira.Start();

    public void Dispose() => _jira.Dispose();

    [Fact]
    public void Assert_a_silent_jira_is_a_problem_after_30_seconds()
    {
        _jira.KeepSilentOn("GET /rest/api/3/search/jql?jql=soup&maxResults=50&fields=summary,status");

        ProgramRun run = JiraScript.Run(new JiraSettings(_jira.Address), "search", "soup");

        Assert.Equal("No answer from 127.0.0.1 within 30 seconds.\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }
}
