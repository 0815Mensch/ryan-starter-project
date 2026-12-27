using System.Net;

namespace Starter.Tests;

public sealed class JiraMoveTests : IDisposable
{
    private const string Read = "GET /rest/api/3/issue/ABC-12?fields=status&expand=transitions";

    private const string Move = "POST /rest/api/3/issue/ABC-12/transitions";

    private const string Issue = """
        {
          "key": "ABC-12",
          "fields": { "status": { "name": "In Progress" } },
          "transitions": [
            { "id": "21", "name": "Serve", "to": { "name": "Human Review" } },
            { "id": "31", "name": "Finish", "to": { "name": "Done" } },
            { "id": "41", "name": "Throw away", "to": { "name": "Done" } }
          ]
        }
        """;

    private readonly MockServer _jira = new MockServer();

    public JiraMoveTests() => _jira.Start();

    public void Dispose() => _jira.Dispose();

    [Theory]
    [InlineData("Done")]
    [InlineData("dONE")]
    public void Assert_an_issue_moves_with_the_first_transition_to_the_status(string status)
    {
        _jira.Answer(Read, HttpStatusCode.OK, Issue);
        _jira.Answer(Move, HttpStatusCode.NoContent, "");

        ProgramRun run = RunMove(status);

        Assert.Equal("ABC-12 In Progress -> Done\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        Assert.Equal("""{"transition":{"id":"31"}}""", Assert.Single(_jira.Requests, IsMove).Body);
    }

    [Fact]
    public void Assert_an_issue_already_in_the_status_is_left_alone()
    {
        _jira.Answer(Read, HttpStatusCode.OK, Issue);

        ProgramRun run = RunMove("in progress");

        Assert.Equal("ABC-12 is already In Progress.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsMove);
    }

    [Theory]
    [InlineData("Finish")]
    [InlineData("Eaten")]
    [InlineData("")]
    public void Assert_another_name_lists_the_statuses_and_changes_nothing(string status)
    {
        _jira.Answer(Read, HttpStatusCode.OK, Issue);

        ProgramRun run = RunMove(status);

        Assert.Equal(
            $"ABC-12 cannot go from In Progress to \"{status}\". It can go to: Human Review, Done\n",
            run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsMove);
    }

    [Fact]
    public void Assert_an_issue_that_can_go_nowhere_says_so()
    {
        _jira.Answer(Read, HttpStatusCode.OK, """{"fields":{"status":{"name":"Done"}},"transitions":[]}""");

        ProgramRun run = RunMove("Eaten");

        Assert.Equal("ABC-12 cannot go from Done to \"Eaten\". It can go to: nothing\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Theory]
    [InlineData("""{"fields":{"status":{"name":"Done"}}}""")]
    [InlineData("""{"fields":{"status":{"name":"Done"}},"transitions":[null]}""")]
    [InlineData("""{"fields":{"status":{"name":"Done"}},"transitions":[{}]}""")]
    public void Assert_an_answer_without_usable_transitions_is_a_problem(string body)
    {
        _jira.Answer(Read, HttpStatusCode.OK, body);

        ProgramRun run = RunMove("Eaten");

        Assert.Equal("Jira's answer cannot be understood.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Fact]
    public void Assert_a_move_that_jira_refuses_shows_its_message()
    {
        _jira.Answer(Read, HttpStatusCode.OK, Issue);
        _jira.Answer(Move, HttpStatusCode.BadRequest, """{"errors":{"resolution":"Resolution is required."}}""");

        ProgramRun run = RunMove("Done");

        Assert.Equal($"Jira answered {(int)HttpStatusCode.BadRequest}: Resolution is required.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Theory]
    [InlineData(Read)]
    [InlineData(Move)]
    public void Assert_a_refused_login_is_the_only_reason_given(string refusedRequest)
    {
        _jira.Answer(Read, HttpStatusCode.OK, Issue);
        _jira.Answer(refusedRequest, HttpStatusCode.NotFound, """{"errorMessages":["Issue does not exist."]}""");
        _jira.Answer(JiraScript.Myself, HttpStatusCode.Unauthorized, "");

        ProgramRun run = RunMove("Done");

        Assert.Equal(JiraScript.LoginProblem, run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Theory]
    [InlineData("abc-12")]
    [InlineData("ABC-")]
    [InlineData("ABC-12\n")]
    [InlineData("ABC-1/../2")]
    [InlineData("ABC-\u0661")]
    [InlineData("")]
    public void Assert_a_wrong_key_is_refused_before_anything_is_sent(string key)
    {
        ProgramRun run = RunMove("Done", key: key);

        Assert.EndsWith("is not an issue key like ABC-12.\n", run.Output);
        Assert.Equal(1, run.Output.Count(character => character == '\n'));
        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }

    [Theory]
    [InlineData("move", "ABC-12")]
    [InlineData("move", "ABC-12", "Human", "Review")]
    public void Assert_a_missing_or_extra_argument_is_refused(params string[] arguments)
    {
        ProgramRun run = JiraScript.Run(new JiraSettings(_jira.Address), arguments);

        Assert.StartsWith("Wrong command or arguments. Usage: ", run.Output);
        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }

    private ProgramRun RunMove(string status, string key = "ABC-12") =>
        JiraScript.Run(new JiraSettings(_jira.Address), "move", key, status);

    private static bool IsMove(ReceivedRequest request) => request.Line == Move;
}
