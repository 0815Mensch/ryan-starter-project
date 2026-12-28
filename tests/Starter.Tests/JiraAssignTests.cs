using System.Net;

namespace Starter.Tests;

public sealed class JiraAssignTests : IDisposable
{
    private const string LenaId = "5b10ac8d82e05b22cc7d4ef5";

    private const string OtherLenaId = "6c21bd9e93f16c33dd8e5f06";

    private const string LenaName = "Lena Stove";

    private const string Assign = "PUT /rest/api/3/issue/ABC-12/assignee";

    private static readonly string Lena = Users(UserJson(LenaId, LenaName));

    private static readonly string TwoLenas = Users(UserJson(LenaId, LenaName), UserJson(OtherLenaId, LenaName));

    private readonly MockServer _jira = new MockServer();

    public JiraAssignTests() => _jira.Start();

    public void Dispose() => _jira.Dispose();

    [Theory]
    [InlineData("Lena Stove", "Lena%20Stove")]
    [InlineData("lena stove", "lena%20stove")]
    public void Assert_a_display_name_in_any_letter_case_assigns_the_issue(string person, string encodedPerson)
    {
        _jira.Answer(ByName(encodedPerson), HttpStatusCode.OK, Lena);
        _jira.Answer(Assign, HttpStatusCode.NoContent, "");

        ProgramRun run = RunAssign(person);

        Assert.Equal("ABC-12 assigned to Lena Stove.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        Assert.Equal($$"""{"accountId":"{{LenaId}}"}""", Assert.Single(_jira.Requests, IsAssign).Body);
    }

    [Fact]
    public void Assert_an_account_id_after_an_empty_name_lookup_assigns_the_issue()
    {
        _jira.Answer(ByName(LenaId), HttpStatusCode.OK, "[]");
        _jira.Answer(ByAccountId(LenaId), HttpStatusCode.OK, Lena);
        _jira.Answer(Assign, HttpStatusCode.NoContent, "");

        ProgramRun run = RunAssign(LenaId);

        Assert.Equal("ABC-12 assigned to Lena Stove.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        Assert.Equal($$"""{"accountId":"{{LenaId}}"}""", Assert.Single(_jira.Requests, IsAssign).Body);
    }

    [Fact]
    public void Assert_an_account_id_in_other_letter_case_changes_nothing()
    {
        string upperId = LenaId.ToUpperInvariant();
        _jira.Answer(ByName(upperId), HttpStatusCode.OK, "[]");
        _jira.Answer(ByAccountId(upperId), HttpStatusCode.OK, Lena);
        _jira.Answer(JiraScript.Myself, HttpStatusCode.OK, "{}");

        ProgramRun run = RunAssign(upperId);

        Assert.Equal($"No user can be assigned to ABC-12 as \"{upperId}\".\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsAssign);
    }

    [Fact]
    public void Assert_a_part_of_a_display_name_changes_nothing()
    {
        _jira.Answer(ByName("Lena"), HttpStatusCode.OK, Lena);
        _jira.Answer(ByAccountId("Lena"), HttpStatusCode.OK, "[]");
        _jira.Answer(JiraScript.Myself, HttpStatusCode.OK, "{}");

        ProgramRun run = RunAssign("Lena");

        Assert.Equal("No user can be assigned to ABC-12 as \"Lena\".\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsAssign);
    }

    [Fact]
    public void Assert_a_name_shared_by_two_users_lists_both_account_ids_and_changes_nothing()
    {
        _jira.Answer(ByName("Lena%20Stove"), HttpStatusCode.OK, TwoLenas);

        ProgramRun run = RunAssign(LenaName);

        Assert.Equal(
            $"\"Lena Stove\" is the name of 2 users who can be assigned to ABC-12: "
                + $"account ids {LenaId}, {OtherLenaId}. Give one of them instead.\n",
            run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsAssign);
    }

    [Fact]
    public void Assert_a_name_with_no_match_says_so_and_changes_nothing()
    {
        _jira.Answer(ByName("Nobody"), HttpStatusCode.OK, "[]");
        _jira.Answer(ByAccountId("Nobody"), HttpStatusCode.OK, "[]");
        _jira.Answer(JiraScript.Myself, HttpStatusCode.OK, "{}");

        ProgramRun run = RunAssign("Nobody");

        Assert.Equal("No user can be assigned to ABC-12 as \"Nobody\".\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsAssign);
    }

    [Fact]
    public void Assert_a_full_answer_of_1000_users_is_refused_before_matching_even_with_a_match()
    {
        string[] others = OtherUsers(999);
        _jira.Answer(ByName("Lena%20Stove"), HttpStatusCode.OK, Users([.. others, UserJson(LenaId, LenaName)]));

        ProgramRun run = RunAssign(LenaName);

        Assert.Equal(
            "Too many users match \"Lena Stove\" for ABC-12 to decide: give the account id instead.\n",
            run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsAssign);
    }

    [Fact]
    public void Assert_an_answer_of_999_users_still_matches_and_assigns()
    {
        string[] others = OtherUsers(998);
        _jira.Answer(ByName("Lena%20Stove"), HttpStatusCode.OK, Users([.. others, UserJson(LenaId, LenaName)]));
        _jira.Answer(Assign, HttpStatusCode.NoContent, "");

        ProgramRun run = RunAssign(LenaName);

        Assert.Equal("ABC-12 assigned to Lena Stove.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
    }

    [Fact]
    public void Assert_an_error_answer_to_the_account_id_lookup_is_shown_as_jiras_answer()
    {
        _jira.Answer(ByName("bad-id"), HttpStatusCode.OK, "[]");
        string refusal = """{"errors":{"accountId":"Invalid account ID."}}""";
        _jira.Answer(ByAccountId("bad-id"), HttpStatusCode.BadRequest, refusal);

        ProgramRun run = RunAssign("bad-id");

        Assert.Equal($"Jira answered {(int)HttpStatusCode.BadRequest}: Invalid account ID.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsAssign);
    }

    [Fact]
    public void Assert_a_refused_login_is_the_only_reason_given_for_no_match()
    {
        _jira.Answer(ByName("Nobody"), HttpStatusCode.OK, "[]");
        _jira.Answer(ByAccountId("Nobody"), HttpStatusCode.OK, "[]");
        _jira.Answer(JiraScript.Myself, HttpStatusCode.Unauthorized, "");

        ProgramRun run = RunAssign("Nobody");

        Assert.Equal(JiraScript.LoginProblem, run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Fact]
    public void Assert_an_account_id_whose_user_has_another_id_assigns_nothing()
    {
        _jira.Answer(ByName(LenaId), HttpStatusCode.OK, "[]");
        _jira.Answer(ByAccountId(LenaId), HttpStatusCode.OK, Users(UserJson(OtherLenaId, LenaName)));
        _jira.Answer(JiraScript.Myself, HttpStatusCode.OK, "{}");

        ProgramRun run = RunAssign(LenaId);

        Assert.Equal($"No user can be assigned to ABC-12 as \"{LenaId}\".\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsAssign);
    }

    [Fact]
    public void Assert_an_assignment_refused_by_jira_shows_its_message()
    {
        _jira.Answer(ByName("Lena%20Stove"), HttpStatusCode.OK, Lena);
        string refusal = """{"errors":{"assignee":"The user cannot be assigned."}}""";
        _jira.Answer(Assign, HttpStatusCode.BadRequest, refusal);

        ProgramRun run = RunAssign(LenaName);

        Assert.Equal($"Jira answered {(int)HttpStatusCode.BadRequest}: The user cannot be assigned.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Theory]
    [InlineData("abc-12")]
    [InlineData("ABC-")]
    [InlineData("ABC-12\n")]
    [InlineData("ABC-1/../2")]
    public void Assert_a_wrong_key_is_refused_before_anything_is_sent(string key)
    {
        ProgramRun run = RunAssign(LenaName, key: key);

        Assert.EndsWith("is not an issue key like ABC-12.\n", run.Output);
        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }

    [Theory]
    [InlineData("assign", "ABC-12")]
    [InlineData("assign", "ABC-12", "")]
    [InlineData("assign", "ABC-12", "   ")]
    [InlineData("assign", "ABC-12", "Lena", "Stove")]
    public void Assert_a_missing_or_blank_person_shows_the_usage_naming_assign(params string[] arguments)
    {
        ProgramRun run = JiraScript.Run(new JiraSettings(_jira.Address), arguments);

        Assert.StartsWith("Wrong command or arguments. Usage: ", run.Output);
        Assert.Contains("assign <key> <person>", run.Output);
        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }

    [Theory]
    [InlineData("[null]")]
    [InlineData("[{\"displayName\":\"Lena Stove\"}]")]
    [InlineData("[{\"accountId\":\"" + LenaId + "\"}]")]
    public void Assert_a_name_answer_of_another_shape_is_unreadable_and_changes_nothing(string answer)
    {
        _jira.Answer(ByName("Lena%20Stove"), HttpStatusCode.OK, answer);

        ProgramRun run = RunAssign(LenaName);

        Assert.Equal("Jira's answer cannot be understood.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsAssign);
    }

    [Fact]
    public void Assert_an_account_id_answer_with_a_null_user_is_unreadable_and_changes_nothing()
    {
        _jira.Answer(ByName(LenaId), HttpStatusCode.OK, "[]");
        _jira.Answer(ByAccountId(LenaId), HttpStatusCode.OK, "[null]");

        ProgramRun run = RunAssign(LenaId);

        Assert.Equal("Jira's answer cannot be understood.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, IsAssign);
    }

    private ProgramRun RunAssign(string person, string key = "ABC-12") =>
        JiraScript.Run(new JiraSettings(_jira.Address), "assign", key, person);

    private static string ByName(string encodedName) =>
        $"GET /rest/api/3/user/assignable/search?issueKey=ABC-12&maxResults=1000&query={encodedName}";

    private static string ByAccountId(string accountId) =>
        $"GET /rest/api/3/user/assignable/search?issueKey=ABC-12&maxResults=1000&accountId={accountId}";

    private static string UserJson(string accountId, string displayName) =>
        $$"""{"accountId":"{{accountId}}","displayName":"{{displayName}}","active":true}""";

    private static string Users(params string[] users) => "[" + string.Join(",", users) + "]";

    private static string[] OtherUsers(int count) =>
        Enumerable.Range(0, count).Select(number => UserJson($"id-{number}", $"User {number}")).ToArray();

    private static bool IsAssign(ReceivedRequest request) => request.Line == Assign;
}
