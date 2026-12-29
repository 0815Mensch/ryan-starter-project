using System.Net;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ModelProxyFilterTests
{
    private const string OtherCases =
        """
        {"model":"a","input":"Mend","messages":[],"Model":"big:cloud","Truncation":"auto","Think":true,
         "Thinking":{"type":"enabled"},"Output_Config":{"effort":"max"},"Reasoning":{"effort":"high"},
         "Tools":[{"type":"web_search"}],"options":{"num_ctx":1}}
        """;

    private const string MessagesTools =
        """
        {"messages":[],"tools":[{"type":"web_search_20250305","name":"web_search"},
         {"Type":"web_search_20250305","name":"Read","input_schema":{"type":"object"}},
         {"type":"custom","name":"Edit"}]}
        """;

    private const string ResponsesTools =
        """
        {"input":"Mend","tools":[{"type":"web_search"},{"name":"unnamed"},{"type":1},
         {"type":"function","name":"read","Type":"web_search"},
         {"type":"namespace","name":"files","tools":[{"type":"web_search"},{"type":"function","name":"edit"}]}]}
        """;

    private const string MessagesKept =
        """[{"name":"Read","input_schema":{"type":"object"}},{"type":"custom","name":"Edit"}]""";

    private const string ResponsesKept =
        """
        [{"type":"function","name":"read"},{"type":"namespace","name":"files",
        "tools":[{"type":"function","name":"edit"}]}]
        """;

    [Theory]
    [InlineData(ProxyFixture.Messages)]
    [InlineData(ProxyFixture.Responses)]
    public async Task Assert_a_field_name_in_another_case_is_not_forwarded(string path)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        await fixture.PostAsync(path, OtherCases);

        string[] names = [.. fixture.LastRequest.EnumerateObject().Select(field => field.Name)];
        Assert.DoesNotContain(names, name => name.Any(char.IsUpper));
        Assert.DoesNotContain("options", names);
        Assert.Equal(MockModelServer.Model, fixture.LastRequest.GetProperty("model").GetString());
    }

    [Theory]
    [InlineData(ProxyFixture.Messages, MessagesTools, MessagesKept)]
    [InlineData(ProxyFixture.Responses, ResponsesTools, ResponsesKept)]
    public async Task Assert_a_tool_the_server_would_run_is_not_forwarded(string path, string call, string kept)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        await fixture.PostAsync(path, call);

        Assert.Equal(
            kept.ReplaceLineEndings(""),
            fixture.LastRequest.GetProperty("tools").GetRawText());
    }

    [Fact]
    public async Task Assert_a_request_with_a_name_twice_is_refused_and_not_counted()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        ProxyAnswer answer = await fixture.PostAsync(ProxyFixture.Messages, """{"model":"a","model":"b"}""");

        Assert.Equal((int)HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal(0, fixture.Proxy.Usage.Requests);
        Assert.Empty(fixture.Server.Requests);
    }

    [Fact]
    public async Task Assert_a_request_of_a_web_page_is_refused()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();
        using HttpClient page = new HttpClient { BaseAddress = fixture.Proxy.Address };
        page.DefaultRequestHeaders.Add("Origin", "https://example.com");
        using StringContent content = new StringContent(ProxyFixture.MessagesCall);

        using HttpResponseMessage answer = await page.PostAsync(
            ProxyFixture.Messages,
            content,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
        Assert.Empty(fixture.Server.Requests);
    }
}
