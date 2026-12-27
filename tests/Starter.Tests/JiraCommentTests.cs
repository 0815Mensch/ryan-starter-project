using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Starter.Tests;

public sealed class JiraCommentTests : IDisposable
{
    private const string Comment = "POST /rest/api/3/issue/ABC-12/comment";

    private const string Added = """{"id":"100"}""";

    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    private readonly string _file;

    private readonly MockServer _jira = new MockServer();

    public JiraCommentTests()
    {
        _file = Path.Combine(_folder, "comment.txt");
        _jira.Start();
    }

    public void Dispose()
    {
        _jira.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Assert_each_line_with_text_is_a_paragraph_as_written()
    {
        File.WriteAllText(_file, "Soup is \"hot\" \\ <ready>\r\n\r\n   \n  Crème brûlée 🍮\f*as* is\t\n");

        ProgramRun run = RunAcceptedComment();

        Assert.Equal("ABC-12 comment added.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        JsonNode? expected = JsonNode.Parse("""
            {
              "body": {
                "type": "doc",
                "version": 1,
                "content": [
                  {
                    "type": "paragraph",
                    "content": [{ "type": "text", "text": "Soup is \"hot\" \\ <ready>" }]
                  },
                  {
                    "type": "paragraph",
                    "content": [{ "type": "text", "text": "  Crème brûlée 🍮\f*as* is\t" }]
                  }
                ]
              }
            }
            """);
        AssertSameJson(expected, ReadSentBody());
    }

    [Fact]
    public void Assert_an_address_is_a_link_between_the_texts_around_it()
    {
        JsonNode? paragraph = PostLine("Soup: https://menu.example/soup, pie: http://menu.example/pie.");

        AssertSameJson(
            JsonNode.Parse("""
                [
                  { "type": "text", "text": "Soup: " },
                  {
                    "type": "text",
                    "text": "https://menu.example/soup",
                    "marks": [{ "type": "link", "attrs": { "href": "https://menu.example/soup" } }]
                  },
                  { "type": "text", "text": ", pie: " },
                  {
                    "type": "text",
                    "text": "http://menu.example/pie",
                    "marks": [{ "type": "link", "attrs": { "href": "http://menu.example/pie" } }]
                  },
                  { "type": "text", "text": "." }
                ]
                """),
            paragraph);
    }

    [Theory]
    [InlineData("https://menu.example/soup", "https://menu.example/soup")]
    [InlineData("(https://menu.example/soup)", "https://menu.example/soup")]
    [InlineData("https://menu.example/soup_(hot)", "https://menu.example/soup_(hot)")]
    [InlineData("(https://menu.example/soup_(hot)).", "https://menu.example/soup_(hot)")]
    [InlineData("[https://menu.example/a[1]]", "https://menu.example/a[1]")]
    [InlineData("{https://menu.example/a}", "https://menu.example/a")]
    [InlineData("<http://menu.example/a>", "http://menu.example/a")]
    [InlineData("\"https://menu.example/a?b=1&c=2#d\"", "https://menu.example/a?b=1&c=2#d")]
    [InlineData("https://menu.example/a).,;:!?'", "https://menu.example/a")]
    [InlineData("https://menu.example/a.b,c", "https://menu.example/a.b,c")]
    [InlineData("HTTPS://Menu.example/Soup!", "HTTPS://Menu.example/Soup")]
    [InlineData("https://... and https://menu.example", "https://menu.example")]
    public void Assert_an_address_ends_where_a_reader_expects_it(string line, string expected)
    {
        JsonArray texts = Assert.IsType<JsonArray>(PostLine(line));

        JsonNode? link = Assert.Single(texts, text => text?["marks"] is not null);
        Assert.Equal(expected, ReadText(link));
        Assert.Equal(expected, ReadHref(link));
        List<string?> written = texts.Select(ReadText).ToList();
        Assert.Equal(line, string.Concat(written));
        Assert.DoesNotContain("", written);
    }

    [Fact]
    public void Assert_a_byte_order_mark_is_not_part_of_the_comment()
    {
        byte[] file = [.. Encoding.UTF8.Preamble, .. "Soup"u8];

        JsonNode? texts = PostFile(file);

        Assert.Equal("Soup", ReadText(texts?[0]));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \r\n\t\n")]
    [InlineData("\uFEFF")]
    public void Assert_a_file_without_text_is_refused(string text)
    {
        File.WriteAllText(_file, text);

        AssertNothingSent(RunComment(), $"{_file} holds no text.\n");
    }

    [Theory]
    [InlineData(new byte[] { (byte)'a', 0xE4, (byte)'b' })]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF, (byte)'a', 0xE4, (byte)'b' })]
    public void Assert_a_file_that_is_not_utf_8_is_refused(byte[] file)
    {
        File.WriteAllBytes(_file, file);

        AssertNothingSent(RunComment(), $"Cannot read {_file}: ");
    }

    [Theory]
    [InlineData("missing.txt")]
    [InlineData(".")]
    public void Assert_a_missing_file_or_a_folder_is_refused(string name)
    {
        string path = Path.Combine(_folder, name);

        AssertNothingSent(RunComment(path), $"Cannot read {path}: ");
    }

    [Theory]
    [InlineData("comment", "ABC-12")]
    [InlineData("comment", "ABC-12", "soup.txt", "pie.txt")]
    [InlineData("comment", "soup", "soup.txt")]
    public void Assert_wrong_usage_is_refused(params string[] arguments) =>
        AssertNothingSent(JiraScript.Run(new JiraSettings(_jira.Address), arguments), "");

    [Fact]
    public void Assert_a_refused_login_is_the_only_reason_given()
    {
        File.WriteAllText(_file, "Soup");
        _jira.Answer(Comment, HttpStatusCode.NotFound, """{"errorMessages":["Issue does not exist."]}""");
        _jira.Answer(JiraScript.Myself, HttpStatusCode.Unauthorized, "");

        ProgramRun run = RunComment();

        Assert.Equal(JiraScript.LoginProblem, run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    [Fact]
    public void Assert_an_answer_without_a_comment_is_a_problem()
    {
        File.WriteAllText(_file, "Soup");
        _jira.Answer(Comment, HttpStatusCode.OK, "<html>Welcome</html>");

        ProgramRun run = RunComment();

        Assert.Equal("Jira's answer cannot be understood.\n", run.Output);
        Assert.Equal((int)JiraExitCode.Refused, run.ExitCode);
    }

    private static string? ReadText(JsonNode? node) => node?["text"]?.GetValue<string>();

    private static string? ReadHref(JsonNode? node) => node?["marks"]?[0]?["attrs"]?["href"]?.GetValue<string>();

    private JsonNode? PostLine(string line) => PostFile(Encoding.UTF8.GetBytes(line));

    private JsonNode? PostFile(byte[] file)
    {
        File.WriteAllBytes(_file, file);
        ProgramRun run = RunAcceptedComment();
        Assert.Equal((int)JiraExitCode.Done, run.ExitCode);
        return ReadSentBody()?["body"]?["content"]?[0]?["content"];
    }

    private ProgramRun RunAcceptedComment()
    {
        _jira.Answer(Comment, HttpStatusCode.Created, Added);
        return RunComment();
    }

    private ProgramRun RunComment(string? file = null) =>
        JiraScript.Run(new JiraSettings(_jira.Address), "comment", "ABC-12", file ?? _file);

    private JsonNode? ReadSentBody() => JsonNode.Parse(Assert.Single(_jira.Requests).Body);

    private void AssertNothingSent(ProgramRun run, string expectedStart)
    {
        Assert.StartsWith(expectedStart, run.Output);
        Assert.Equal(1, run.Output.Count(character => character == '\n'));
        Assert.Equal((int)JiraExitCode.WrongUsage, run.ExitCode);
        Assert.Empty(_jira.Requests);
    }

    private static void AssertSameJson(JsonNode? expected, JsonNode? actual) =>
        Assert.True(JsonNode.DeepEquals(expected, actual), actual?.ToJsonString());
}
