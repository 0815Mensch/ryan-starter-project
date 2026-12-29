namespace Starter.Tests;

public sealed class JiraTimeoutTests : IDisposable
{
    private readonly MockServer _jira = new MockServer();

    public JiraTimeoutTests() => _jira.Start();

    public void Dispose() => _jira.Dispose();

    [Fact]
    public void Assert_a_silent_jira_is_a_problem_after_the_set_time_limit()
    {
        _jira.KeepSilentOn(JiraScript.SoupSearch);

        ProgramRun run = JiraScript.SearchForSoup(new JiraSettings(_jira.Address, SecondsToAnswer: "2"));

        Assert.Equal("No answer from 127.0.0.1 within 2 seconds.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData("", 30)]
    [InlineData("1", 1)]
    [InlineData("3600", 3600)]
    public void Assert_the_time_limit_follows_the_setting(string? setting, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), JiraSite.ReadTimeLimit(setting));

    [Theory]
    [InlineData("0")]
    [InlineData("3601")]
    [InlineData("soon")]
    public void Assert_another_time_limit_is_wrong_usage(string setting)
    {
        ProgramRun run = JiraScript.SearchForSoup(new JiraSettings(_jira.Address, SecondsToAnswer: setting));

        Assert.Equal("JIRA_SECONDS_TO_ANSWER is not a whole number from 1 to 3600.\n", run.Output);
        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }
}
