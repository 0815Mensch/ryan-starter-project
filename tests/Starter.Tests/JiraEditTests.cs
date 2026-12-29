using System.Net;
using System.Text.Json.Nodes;
using static Starter.Tests.JiraAnswers;
using static Starter.Tests.JiraJson;

namespace Starter.Tests;

public sealed class JiraEditTests : IDisposable
{
    private const string Edit = "PUT /rest/api/3/issue/ABC-12";

    private const string ReadDescription = "GET /rest/api/3/issue/ABC-12?fields=description";

    private const string Page = "https://menu.example/soup";

    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    private readonly string _file;

    private readonly MockServer _jira = new MockServer();

    public JiraEditTests()
    {
        _file = Path.Combine(_folder, "ticket.md");
        _jira.Start();
    }

    public void Dispose()
    {
        _jira.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Assert_a_summary_alone_is_changed_without_reading_the_issue()
    {
        ProgramRun run = RunAcceptedEdit("Summary: Stir soup\n\n");

        Assert.Equal("ABC-12 summary changed.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        Assert.Equal("""{"fields":{"summary":"Stir soup"}}""", Assert.Single(_jira.Requests).Body);
    }

    [Theory]
    [InlineData("Leek", "ABC-12 description changed.\n", null)]
    [InlineData("Summary: Stir soup\nLeek", "ABC-12 summary and description changed.\n", "Stir soup")]
    public void Assert_what_the_file_holds_is_changed_in_one_request(
        string ticket,
        string expected,
        string? summary)
    {
        AnswerDescription(Doc(Paragraph(Text("Soup"))));

        ProgramRun run = RunAcceptedEdit(ticket);

        Assert.Equal(expected, run.Output);
        JsonObject fields = ReadSentFields();
        Assert.Equal(summary, fields["summary"]?.GetValue<string>());
        AssertSameJson(Doc(Paragraph(Text("Leek"))), fields["description"]);
    }

    [Fact]
    public void Assert_a_summary_line_below_the_first_stays_in_the_description()
    {
        AnswerDescription(Doc(Paragraph(Text("Soup"))));

        ProgramRun run = RunAcceptedEdit("Leek\nSummary: of the menu");

        Assert.Equal("ABC-12 description changed.\n", run.Output);
        JsonNode expected = Doc(Paragraph(Text("Leek")), Paragraph(Text("Summary: of the menu")));
        AssertSameJson(expected, ReadSentFields()["description"]);
    }

    [Theory]
    [InlineData(10, "ABC-12 description changed.\n")]
    [InlineData(11, " nests lists more than 10 deep.\n")]
    [InlineData(5000, " nests lists more than 10 deep.\n")]
    public void Assert_lists_may_be_nested_10_deep(int levels, string expected)
    {
        AnswerDescription(Doc());
        IEnumerable<string> items = Enumerable.Range(0, levels).Select(level => new string(' ', level) + "- leek");

        ProgramRun run = RunAcceptedEdit(string.Join('\n', items));

        Assert.EndsWith(expected, run.Output);
    }

    [Fact]
    public void Assert_what_read_prints_is_written_back_as_the_same_document()
    {
        JsonObject original = Doc(
            Heading(level: 3, Text("Steps for "), Text("soup()", CodeMark())),
            Paragraph(Text("See "), Link(Page), Text(", "), Text("the page", LinkMark(Page)), Text(".")),
            Paragraph(Text("run", CodeMark(), LinkMark(Page)), Text(" and \t tabs 👨\u200d🍳")),
            Node(
                "bulletList",
                Item(Paragraph(Text("broth")), Paragraph(Text("hot")), Node("bulletList", Item(Paragraph()))),
                Item(Code("md", "```\n  soup\n\n```"))),
            Node(
                "orderedList",
                Item(Paragraph(Text("boil")), Node("taskList", Task("DONE", Text("lid on"))))),
            Node("taskList", Task("TODO"), Node("taskList", Task("TODO", Link(Page)))),
            Node("codeBlock"));
        _jira.AnswerIssue(original);
        _jira.AnswerComments(total: 0);
        string read = Run("read", "ABC-12").Output;
        string printed = read.Split("Description:\n")[1].Split("Comments:")[0];
        AnswerDescription(original);

        ProgramRun run = RunAcceptedEdit(printed);

        Assert.Equal("ABC-12 description changed.\n", run.Output);
        AssertSameJson(RemoveLocalIds(original.DeepClone()), RemoveLocalIds(ReadSentFields()["description"]));
    }

    public static TheoryData<string> AcceptedLosses() => new TheoryData<string>(
        ToText(Paragraph(Text("Soup", Node("strong")), Text(" is "), Text("hot", Node("em")))),
        ToText(Paragraph(), Paragraph(Text("Soup")), Paragraph(Text("   "))),
        ToText(Paragraph(Text("  Soup  ")), Heading(level: 1, Text("Pie "))),
        ToText(Node("taskList", Task("TODO", Text(" a")))),
        ToText(Paragraph(Text(" "), Text("stir", CodeMark()), Text(" it"))),
        ToText(Paragraph(Node("inlineCard").WithAttribute("url", Page))),
        ToText(Node("blockCard").WithAttribute("url", Page)),
        ToText(Paragraph(Node("emoji").WithAttribute("text", "🍲").WithAttribute("shortName", ":soup:"))),
        ToText(Paragraph(Text($"At {Page}."))),
        ToText(Paragraph(Text("https://menu.", Node("strong")), Text("example/soup"))),
        ToText(Paragraph(Text("Soup")).WithAttribute("localId", "a1")),
        ToText(Heading(level: 1, Text("Soup")).WithAttribute("localId", "a2")),
        ToText(Node("orderedList", Item(Paragraph(Text("boil")))).WithAttribute("order", 1)),
        ToText(Code("", "stir")),
        ToText(Centre(Paragraph(Text("Soup")))),
        "null");

    [Theory]
    [MemberData(nameof(AcceptedLosses))]
    public void Assert_accepted_losses_do_not_stop_an_edit(string description)
    {
        AnswerDescription(JsonNode.Parse(description));

        ProgramRun run = RunAcceptedEdit("Leek");

        Assert.Equal("ABC-12 description changed.\n", run.Output);
    }

    public static TheoryData<string, string> LostContent() => new TheoryData<string, string>
    {
        { ToText(Node("table", Node("tableRow", Node("tableCell", Paragraph(Text("leek")))))), "[table]" },
        { ToText(Node("mediaSingle", Node("media"))), "[mediaSingle]" },
        { ToText(Paragraph(Text("Ask "), Node("mention").WithAttribute("text", "@Lena"))), "Ask @Lena" },
        { ToText(Paragraph(Text("Soup"), Node("hardBreak"), Text("Bread"))), "Soup" },
        { ToText(Paragraph(Text("Fine")), Paragraph(Text("- leek"))), "- leek" },
        { ToText(Paragraph(Text("1984. A year"))), "1984. A year" },
        { ToText(Paragraph(Text("```"))), "```" },
        {
            ToText(
                Node("bulletList", Item(Paragraph(Text("Soup")))),
                Node("bulletList", Item(Paragraph(Text("Bread"))))),
            "- Bread"
        },
        { ToText(Paragraph(Text("So\u200bup"))), "Soup" },
        { ToText(Paragraph(Text("note", LinkMark("ftp://menu.example")))), "[note](ftp://menu.example)" },
        { ToText(Heading(level: 1, Text("Soup"), Node("hardBreak"), Text("Bread"))), "# Soup Bread" },
    };

    [Theory]
    [MemberData(nameof(LostContent))]
    public void Assert_a_description_that_would_not_come_back_is_kept(string description, string line)
    {
        AnswerDescription(JsonNode.Parse(description));

        ProgramRun run = RunAcceptedEdit("Summary: Stir soup\nLeek");

        Assert.Equal(
            $"ABC-12's description cannot be written back unchanged, from \"{line}\" on: "
                + "change it in Jira or with the tracker's own tools.\n",
            run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.Equal(ReadDescription, Assert.Single(_jira.Requests).Line);
    }

    [Theory]
    [InlineData("edit", "ABC-12")]
    [InlineData("edit", "abc-12", "ticket.md")]
    [InlineData("edit", "ABC-12", "ticket.md", "soup.md")]
    [InlineData("edit", "ABC-12", "missing.md")]
    public void Assert_wrong_usage_of_edit_sends_nothing(params string[] arguments)
    {
        ProgramRun run = Run(arguments);

        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }

    [Theory]
    [InlineData("", " holds no text.\n")]
    [InlineData("Summary:", " has nothing after Summary:.\n")]
    [InlineData("```", " has a code block without its closing ```.\n")]
    public void Assert_a_bad_file_of_an_edit_sends_nothing(string text, string reason)
    {
        ProgramRun run = RunAcceptedEdit(text);

        Assert.Equal(_file + reason, run.Output);
        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "Jira answered 404: Issue does not exist.\n")]
    [InlineData(HttpStatusCode.Unauthorized, JiraScript.LoginProblem)]
    public void Assert_a_missing_issue_or_a_refused_login_stops_an_edit(HttpStatusCode login, string expected)
    {
        _jira.Answer(ReadDescription, HttpStatusCode.NotFound, """{"errorMessages":["Issue does not exist."]}""");
        _jira.Answer(JiraScript.Myself, login, "{}");

        ProgramRun run = RunAcceptedEdit("Leek");

        Assert.Equal(expected, run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.DoesNotContain(_jira.Requests, request => request.Line == Edit);
    }

    private static JsonObject Centre(JsonObject block)
    {
        block["marks"] = new JsonArray(Node("alignment").WithAttribute("align", "center"));
        return block;
    }

    private static string ToText(params JsonNode[] blocks) => Doc(blocks).ToJsonString();

    private void AnswerDescription(JsonNode? description) =>
        _jira.AnswerFields(ReadDescription, new JsonObject { ["description"] = description?.DeepClone() });

    private ProgramRun RunAcceptedEdit(string ticket)
    {
        File.WriteAllText(_file, ticket);
        _jira.Answer(Edit, HttpStatusCode.NoContent, "");
        return Run("edit", "ABC-12", _file);
    }

    private ProgramRun Run(params string[] arguments) =>
        JiraScript.Run(new JiraSettings(_jira.Address), arguments);

    private JsonObject ReadSentFields()
    {
        ReceivedRequest sent = Assert.Single(_jira.Requests, request => request.Line == Edit);
        return Assert.IsType<JsonObject>(JsonNode.Parse(sent.Body)?["fields"]);
    }
}
