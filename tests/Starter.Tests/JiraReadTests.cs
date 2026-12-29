using System.Net;
using System.Text.Json.Nodes;
using static Starter.Tests.JiraAnswers;
using static Starter.Tests.JiraJson;

namespace Starter.Tests;

public sealed class JiraReadTests : IDisposable
{
    private const string Page = "https://menu.example/soup";

    private const string Morning = "2026-01-02T08:00:00.000+0100";

    private const string Evening = "2026-01-02T20:00:00.000+0100";

    private const string PrintedStory = $"""
        ABC-12 Story [In Progress]
        Assignee: Lena Stove
        Summary: Make soup
        Description:
          ## Story
          As a cook, see {Page} and `stir()`
          - broth
            - salt
          3. boil
             ```sh
             stir
               harder
             ```
          - [ ] hot
            - [x] very hot
        Comments:
        --- Lena Stove, {Morning}
          Taste it
          twice
        --- Tom Pan, {Evening}
          Done.

        """;

    private readonly MockServer _jira = new MockServer();

    public JiraReadTests() => _jira.Start();

    public void Dispose() => _jira.Dispose();

    [Fact]
    public void Assert_an_issue_is_printed_with_its_fields_description_and_comments()
    {
        _jira.AnswerIssue(BuildStory());
        _jira.AnswerComments(
            total: 2,
            CommentJson("Tom Pan", Evening, Doc(Paragraph(Text("Done.")))),
            CommentJson("Lena Stove", Morning, Doc(Paragraph(Text("Taste it")), Paragraph(Text("twice")))));

        ProgramRun run = RunRead();

        Assert.Equal(PrintedStory.ReplaceLineEndings("\n"), run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
    }

    [Fact]
    public void Assert_an_issue_with_nothing_set_says_nobody_and_none()
    {
        _jira.Answer(
            ReadIssue,
            HttpStatusCode.OK,
            """
            {"fields":{"issuetype":{"name":"Bug"},"status":{"name":"Done"},"assignee":null,
            "summary":"Cold soup","description":null}}
            """);
        _jira.AnswerComments(total: 0);

        ProgramRun run = RunRead();

        Assert.Equal(
            "ABC-12 Bug [Done]\nAssignee: nobody\nSummary: Cold soup\nDescription: none\nComments: none\n",
            run.Output);
    }

    [Fact]
    public void Assert_older_comments_left_out_are_counted()
    {
        _jira.AnswerIssue(Doc(Paragraph(Text("Soup"))));
        _jira.AnswerComments(total: 130, CommentJson("Tom Pan", Evening, Doc(Paragraph(Text("Done.")))));

        ProgramRun run = RunRead();

        Assert.Contains($"Comments:\nOlder comments not shown: 129.\n--- Tom Pan, {Evening}\n", run.Output);
    }

    [Fact]
    public void Assert_other_content_is_shown_by_its_text_address_or_type()
    {
        _jira.AnswerIssue(BuildOtherContent());
        _jira.AnswerComments(total: 0);

        ProgramRun run = RunRead();

        string expected = $"""
            Description:
              @Lena :soup: TASTED 2026-01-02 {Page}
              bold
              {Page}
              [date]
              [blockTaskItem]
              chives
              [table]
              [tableRow]
              [tableCell]
              leek
              [mediaSingle]
              [media]
            Comments: none

            """;
        Assert.EndsWith(expected.ReplaceLineEndings("\n"), run.Output);
    }

    [Fact]
    public void Assert_tabs_and_joiners_are_printed_and_other_invisible_characters_are_not()
    {
        _jira.AnswerIssue(Doc(Code("", "\tstir\u001b\u200b 👨\u200d🍳")));
        _jira.AnswerComments(total: 0);

        ProgramRun run = RunRead();

        Assert.Contains("\n  \tstir 👨\u200d🍳\n", run.Output);
    }

    [Fact]
    public void Assert_a_code_block_holding_a_fence_gets_a_longer_one()
    {
        _jira.AnswerIssue(Doc(Code("md", "```\nsoup\n```")));
        _jira.AnswerComments(total: 0);

        ProgramRun run = RunRead();

        Assert.Contains("\n  ````md\n  ```\n  soup\n  ```\n  ````\n", run.Output);
    }

    [Fact]
    public void Assert_a_null_inside_a_document_cannot_be_understood()
    {
        JsonObject paragraph = Paragraph();
        JsonNode? missing = null;
        paragraph["content"] = new JsonArray(missing);
        _jira.AnswerIssue(Doc(paragraph));
        _jira.AnswerComments(total: 0);

        ProgramRun run = RunRead();

        Assert.Equal("Jira's answer cannot be understood.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "Jira answered 404: Issue does not exist.\n")]
    [InlineData(HttpStatusCode.Unauthorized, JiraScript.LoginProblem)]
    public void Assert_a_missing_issue_or_a_refused_login_is_the_reason(HttpStatusCode login, string expected)
    {
        _jira.Answer(ReadIssue, HttpStatusCode.NotFound, """{"errorMessages":["Issue does not exist."]}""");
        _jira.Answer(JiraScript.Myself, login, "{}");

        ProgramRun run = RunRead();

        Assert.Equal(expected, run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Theory]
    [InlineData("read")]
    [InlineData("read", "abc-1")]
    [InlineData("read", "ABC-12", "ABC-13")]
    public void Assert_wrong_usage_of_read_sends_nothing(params string[] arguments)
    {
        ProgramRun run = JiraScript.Run(new JiraSettings(_jira.Address), arguments);

        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }

    private static JsonObject BuildStory() => Doc(
        Heading(level: 2, Text("Story")),
        Paragraph(Text("As a cook, see "), Link(Page), Text(" and "), Text("stir()", CodeMark())),
        Node(
            "bulletList",
            Item(Paragraph(Text("broth")), Node("bulletList", Item(Paragraph(Text("salt")))))),
        Node(
            "orderedList",
            Item(Paragraph(Text("boil")), Code("sh", "stir\n  harder"))).WithAttribute("order", 3),
        Node(
            "taskList",
            Task("TODO", Text("hot")),
            Node("taskList", Task("DONE", Text("very hot")))));

    private static JsonObject BuildOtherContent() => Doc(
        Paragraph(
            Node("mention").WithAttribute("text", "@Lena"),
            Text(" "),
            Node("emoji").WithAttribute("shortName", ":soup:"),
            Text(" "),
            Node("status").WithAttribute("text", "TASTED"),
            Text(" "),
            Node("date").WithAttribute("timestamp", "1767312000000"),
            Text(" "),
            Node("inlineCard").WithAttribute("url", Page),
            Node("hardBreak"),
            Text("bold", Node("strong"))),
        Node("blockCard").WithAttribute("url", Page),
        Paragraph(Node("date").WithAttribute("timestamp", "999999999999999999")),
        Node("taskList", Node("blockTaskItem", Paragraph(Text("chives")))),
        Node("table", Node("tableRow", Node("tableCell", Paragraph(Text("leek"))))),
        Node("mediaSingle", Node("media")));

    private static JsonObject CommentJson(string author, string created, JsonObject body) => new JsonObject
    {
        ["author"] = new JsonObject { ["displayName"] = author },
        ["created"] = created,
        ["body"] = body,
    };

    private ProgramRun RunRead() => JiraScript.Run(new JiraSettings(_jira.Address), "read", "ABC-12");
}
