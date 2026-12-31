using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using static Starter.Tests.JiraJson;
using static Starter.Tests.JiraUsers;

namespace Starter.Tests;

public sealed class JiraCreateTests : IDisposable
{
    private const string Create = "POST /rest/api/3/issue";

    private const string Created = """{"id":"100","key":"ABC-13","self":"https://menu.example/100"}""";

    private const string Ticket = "Summary: Make soup\n\nSoup\n";

    private const string Page = "https://menu.example/soup";

    private static readonly string ProjectUsers = SearchAssignable("project=ABC");

    private static readonly string LenaByName = $"{ProjectUsers}&query=Lena%20Stove";

    private const string Markup = $"""
        Summary:  Make soup 

        ## Story
          As a cook, see [the page]({Page}) and `stir()`.  
        * broth
          - salt
        3. boil

           ```sh
           stir
             harder
           ```
        4) serve
        - [ ] hot
          - [x] very hot
        """;

    private readonly JiraWorkspace _workspace = new JiraWorkspace();

    public void Dispose() => _workspace.Dispose();

    [Fact]
    public void Assert_a_story_is_created_from_the_file_and_its_key_printed()
    {

        ProgramRun run = RunCreate(Markup);

        Assert.Equal("ABC-13 created.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        JsonObject fields = new JsonObject
        {
            ["project"] = new JsonObject { ["key"] = "ABC" },
            ["issuetype"] = new JsonObject { ["name"] = "Story" },
            ["summary"] = "Make soup",
            ["description"] = BuildMarkupDocument(),
        };
        AssertSameJson(new JsonObject { ["fields"] = fields }, RemoveLocalIds(ReadSentBody()));
    }

    [Fact]
    public void Assert_every_checkbox_and_checkbox_list_has_its_own_id()
    {
        RunCreate("Summary: Soup\n- [ ] hot\n  - [ ] salty\n- [ ] thick\n");

        JsonArray items = Assert.IsType<JsonArray>(ReadDescription()[0]?["content"]);
        JsonArray nested = Assert.IsType<JsonArray>(items[1]?["content"]);
        string[] ids =
        [
            .. ReadDescription().Select(ReadId),
            .. items.Select(ReadId),
            .. nested.Select(ReadId),
        ];
        Assert.Equal(5, ids.Distinct().Count());
    }

    [Theory]
    [InlineData("--parent", "ABC-1", "--label", "kitchen")]
    [InlineData("--label", "kitchen", "--parent", "ABC-1")]
    public void Assert_the_parent_and_the_label_are_sent_in_either_order(params string[] options)
    {
        ProgramRun run = RunCreate(Ticket, options: options);

        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        JsonNode fields = ReadSentBody()!["fields"]!;
        AssertSameJson(new JsonObject { ["key"] = "ABC-1" }, fields["parent"]);
        AssertSameJson(new JsonArray("kitchen"), fields["labels"]);
    }

    [Fact]
    public void Assert_the_named_assignee_is_sent_with_the_new_issue()
    {
        _workspace.Jira.Answer(
            LenaByName,
            HttpStatusCode.OK,
            Users(UserJson(LenaId, LenaName)));

        ProgramRun run = RunCreate(Ticket, "Story", "--assignee", LenaName);

        Assert.Equal("ABC-13 created.\n", run.Output);
        ReceivedRequest created = Assert.Single(_workspace.Jira.Requests, request => request.Body.Length > 0);
        AssertSameJson(
            new JsonObject { ["accountId"] = LenaId },
            JsonNode.Parse(created.Body)?["fields"]?["assignee"]);
    }

    [Fact]
    public void Assert_an_unknown_assignee_creates_nothing()
    {
        _workspace.Jira.Answer($"{ProjectUsers}&query=Nobody", HttpStatusCode.OK, "[]");
        _workspace.Jira.Answer($"{ProjectUsers}&accountId=Nobody", HttpStatusCode.OK, "[]");
        _workspace.Jira.Answer(JiraScript.Myself, HttpStatusCode.OK, "{}");

        ProgramRun run = RunCreate(Ticket, "Story", "--assignee", "Nobody");

        Assert.Equal("No user can be assigned to ABC as \"Nobody\".\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.All(_workspace.Jira.Requests, request => Assert.Empty(request.Body));
    }

    [Fact]
    public void Assert_an_assignee_name_shared_by_two_users_creates_nothing()
    {
        _workspace.Jira.Answer(
            LenaByName,
            HttpStatusCode.OK,
            Users(UserJson(LenaId, LenaName), UserJson(OtherLenaId, LenaName)));

        ProgramRun run = RunCreate(Ticket, "Story", "--assignee", LenaName);

        Assert.Equal(
            $"\"Lena Stove\" is the name of 2 users who can be assigned to ABC: "
                + $"account ids {LenaId}, {OtherLenaId}. Give one of them instead.\n",
            run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
        Assert.All(_workspace.Jira.Requests, request => Assert.Empty(request.Body));
    }

    [Theory]
    [InlineData("bug", "Bug")]
    [InlineData("EPIC", "Epic")]
    [InlineData("Story", "Story")]
    public void Assert_a_type_in_any_letter_case_is_sent_as_jira_names_it(string entered, string expected)
    {
        RunCreate(Ticket, type: entered);

        Assert.Equal(expected, ReadSentBody()?["fields"]?["issuetype"]?["name"]?.GetValue<string>());
    }

    [Fact]
    public void Assert_a_file_with_a_byte_order_mark_and_windows_line_ends_is_read()
    {
        byte[] file = [.. Encoding.UTF8.Preamble, .. "Summary: Crème brûlée\r\n\r\nBurn it\r\n"u8];
        File.WriteAllBytes(_workspace.TicketPath, file);
        _workspace.Jira.Answer(Create, HttpStatusCode.Created, Created);

        ProgramRun run = _workspace.Run("create", "ABC", "Story", _workspace.TicketPath);

        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        Assert.Equal("Crème brûlée", ReadSentBody()?["fields"]?["summary"]?.GetValue<string>());
        AssertSameJson(new JsonArray(Paragraph(Text("Burn it"))), ReadDescription());
    }

    [Fact]
    public void Assert_a_later_summary_line_stays_in_the_description()
    {
        AssertWritten("Summary: of the menu", Paragraph(Text("Summary: of the menu")));
    }

    [Fact]
    public void Assert_a_tab_indents_a_line_by_one_character()
    {
        AssertWritten(
            " - broth\n\t- salt\n- stock\n\t- bone",
            Node(
                "bulletList",
                Item(Paragraph(Text("broth"))),
                Item(Paragraph(Text("salt"))),
                Item(Paragraph(Text("stock")), Node("bulletList", Item(Paragraph(Text("bone")))))));
    }

    [Fact]
    public void Assert_an_indented_heading_ends_the_list()
    {
        AssertWritten(
            "- broth\n  # Salt",
            Node("bulletList", Item(Paragraph(Text("broth")))),
            Heading(level: 1, Text("Salt")));
    }

    [Fact]
    public void Assert_text_under_a_checkbox_stands_on_its_own()
    {
        AssertWritten(
            "- [ ] hot\n  with steam",
            Node("taskList", Task("TODO", Text("hot"))),
            Paragraph(Text("with steam")));
    }

    [Theory]
    [InlineData("[note](see below)")]
    [InlineData("#leek and 3.5 litres")]
    [InlineData("`` and [](x)")]
    public void Assert_what_only_looks_like_markup_stays_as_written(string line)
    {
        AssertWritten(line, Paragraph(Text(line)));
    }

    [Theory]
    [InlineData("mailto:cook@menu.example")]
    [InlineData("https://menu.example/soup_(hot)")]
    public void Assert_a_named_link_takes_its_whole_address(string address)
    {
        AssertWritten($"([ask]({address}))", Paragraph(Text("("), Text("ask", LinkMark(address)), Text(")")));
    }

    [Fact]
    public void Assert_code_in_a_named_link_is_both()
    {
        AssertWritten($"[`stir`]({Page})", Paragraph(Text("stir", CodeMark(), LinkMark(Page))));
    }

    [Fact]
    public void Assert_a_code_block_may_start_a_list_item()
    {
        AssertWritten(
            "-\n  ```\n  stir\n\n  taste\n   ```  ",
            Node("bulletList", Item(Node("codeBlock", Text("stir\n\ntaste")))));
    }

    [Theory]
    [InlineData("abc", "Story")]
    [InlineData("ABC-1", "Story")]
    [InlineData("ABC", "Task")]
    [InlineData("ABC", "1")]
    [InlineData("ABC", "Story", "--parent", "soup")]
    [InlineData("ABC", "Story", "--label", " ")]
    [InlineData("ABC", "Story", "--label")]
    [InlineData("ABC", "Story", "--owner", "Lena")]
    [InlineData("ABC", "Story", "--label", "a", "--label", "b")]
    [InlineData("ABC", "Story", "--assignee", " ")]
    [InlineData("ABC", "Story", "--assignee", "a", "--assignee", "b")]
    public void Assert_a_wrong_argument_sends_nothing(string project, string type, params string[] options)
    {
        File.WriteAllText(_workspace.TicketPath, Ticket);

        AssertNothingSent(_workspace.Run(["create", project, type, _workspace.TicketPath, .. options]));
    }

    [Theory]
    [InlineData("", " holds no text.\n")]
    [InlineData(" \n\n", " holds no text.\n")]
    [InlineData("Summary:   \nSoup", " has nothing after Summary:.\n")]
    [InlineData("Soup", " needs a Summary: line and a description.\n")]
    [InlineData("Soup\nSummary: Soup", " needs a Summary: line and a description.\n")]
    [InlineData("```\nSummary: Soup\n```", " needs a Summary: line and a description.\n")]
    [InlineData("Summary: Soup\n\n", " needs a Summary: line and a description.\n")]
    [InlineData("Summary: Soup\n```\nstir", " has a code block without its closing ```.\n")]
    public void Assert_a_bad_file_says_why_and_sends_nothing(string text, string reason)
    {
        File.WriteAllText(_workspace.TicketPath, text);

        ProgramRun run = _workspace.Run("create", "ABC", "Story", _workspace.TicketPath);

        Assert.Equal(_workspace.TicketPath + reason, run.Output);
        AssertNothingSent(run);
    }

    [Fact]
    public void Assert_a_missing_file_or_one_that_is_not_utf_8_sends_nothing()
    {
        AssertNothingSent(_workspace.Run("create", "ABC", "Story", _workspace.TicketPath));
        File.WriteAllBytes(_workspace.TicketPath, [(byte)'a', 0xE4]);
        AssertNothingSent(_workspace.Run("create", "ABC", "Story", _workspace.TicketPath));
        AssertNothingSent(_workspace.Run("create", "ABC", "Story"));
    }

    [Fact]
    public void Assert_a_refusal_by_jira_shows_its_message()
    {
        File.WriteAllText(_workspace.TicketPath, Ticket);
        _workspace.Jira.Answer(Create, HttpStatusCode.BadRequest, """{"errors":{"project":"No such project."}}""");
        _workspace.Jira.Answer(JiraScript.Myself, HttpStatusCode.OK, "{}");

        ProgramRun run = _workspace.Run("create", "ABC", "Story", _workspace.TicketPath);

        Assert.Equal("Jira answered 400: No such project.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    private static JsonObject BuildMarkupDocument() => Doc(
        Heading(level: 2, Text("Story")),
        Paragraph(
            Text("As a cook, see "),
            Text("the page", LinkMark(Page)),
            Text(" and "),
            Text("stir()", CodeMark()),
            Text(".")),
        Node("bulletList", Item(Paragraph(Text("broth")), Node("bulletList", Item(Paragraph(Text("salt")))))),
        Node(
            "orderedList",
            Item(Paragraph(Text("boil")), Code("sh", "stir\n  harder")),
            Item(Paragraph(Text("serve")))).WithAttribute("order", 3),
        Node("taskList", Task("TODO", Text("hot")), Node("taskList", Task("DONE", Text("very hot")))));

    private static string ReadId(JsonNode? node) => node?["attrs"]?["localId"]?.GetValue<string>() ?? "";

    private static void AssertNothingSent(IEnumerable<ReceivedRequest> requests, ProgramRun run)
    {
        Assert.Equal(1, run.Output.Count(character => character == '\n'));
        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(requests);
    }

    private void AssertNothingSent(ProgramRun run) => AssertNothingSent(_workspace.Jira.Requests, run);

    private void AssertWritten(string description, params JsonNode[] expected)
    {
        RunCreate($"Summary: Soup\n{description}\n");

        AssertSameJson(new JsonArray(expected), RemoveLocalIds(ReadDescription()));
    }

    private ProgramRun RunCreate(string ticket, string type = "Story", params string[] options)
    {
        File.WriteAllText(_workspace.TicketPath, ticket);
        _workspace.Jira.Answer(Create, HttpStatusCode.Created, Created);
        return _workspace.Run(["create", "ABC", type, _workspace.TicketPath, .. options]);
    }

    private JsonNode? ReadSentBody() => JsonNode.Parse(Assert.Single(_workspace.Jira.Requests).Body);

    private JsonArray ReadDescription() =>
        Assert.IsType<JsonArray>(ReadSentBody()?["fields"]?["description"]?["content"]);
}
