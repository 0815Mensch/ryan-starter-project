namespace Starter.Tests;

public sealed class JiraTimeoutTests : IDisposable
{
    private readonly MockServer _jira = new MockServer();

    public JiraTimeoutTests() => _jira.Start();

    public void Dispose() => _jira.Dispose();

    [Fact]
    public void Assert_a_silent_jira_is_a_problem_after_30_seconds()
    {
        _jira.KeepSilentOn(JiraScript.SoupSearch);

        ProgramRun run = JiraScript.SearchForSoup(new JiraSettings(_jira.Address));

        Assert.Equal("No answer from 127.0.0.1 within 30 seconds.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }
}
