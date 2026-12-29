using System.Net;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class MockScriptTests
{
    private const string Script =
        """
        [
          {"tool": {"name": "Read", "input": {"file_path": "shelf.cs"}}, "inputTokens": 60000},
          {"error": {"status": 500, "message": "error parsing tool call"}},
          {"text": "The shelf is mended."}
        ]
        """;

    [Fact]
    public void Assert_a_script_of_the_mock_server_is_read_in_its_order()
    {
        MockAnswer[] expected =
        [
            new ToolAnswer("Read", """{"file_path": "shelf.cs"}""") { InputTokens = 60_000 },
            new ErrorAnswer(HttpStatusCode.InternalServerError, "error parsing tool call"),
            new TextAnswer("The shelf is mended."),
        ];

        Assert.Equal(expected, MockScript.Read(Script));
    }

    [Fact]
    public void Assert_an_answer_of_no_known_kind_is_refused() =>
        Assert.Throws<FormatException>(() => MockScript.Read("""[{"picture": "shelf"}]"""));
}
