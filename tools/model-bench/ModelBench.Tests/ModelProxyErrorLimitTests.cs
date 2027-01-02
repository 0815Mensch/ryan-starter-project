using System.Net;
using ModelBench.Local;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ModelProxyErrorLimitTests
{
    private const int Refused = (int)HttpStatusCode.BadRequest;

    private const int Failed = (int)HttpStatusCode.InternalServerError;

    private const string StreamedCall = """{"model":"m","stream":true,"messages":[]}""";

    [Theory]
    [InlineData(2)]
    [InlineData(20)]
    public async Task Assert_the_request_after_too_many_errors_in_a_row_is_refused(int turns)
    {
        await using ProxyFixture fixture = await StartAsync(
            turns,
            MockServerError.RejectedToolCall,
            MockServerError.RejectedToolCall);

        int[] statuses = [await AskAsync(fixture), await AskAsync(fixture), await AskAsync(fixture)];

        Assert.Equal([Failed, Failed, Refused], statuses);
        Assert.Equal(2, fixture.Server.Requests.Count);
        Assert.Equal(2, fixture.Proxy.Usage.Requests);
        Assert.Equal(ProxyStop.None, fixture.Proxy.Usage.Stop);
    }

    [Fact]
    public async Task Assert_an_answer_that_is_cut_off_counts_as_one_error()
    {
        await using ProxyFixture fixture = await StartAsync(
            turns: 20,
            new CutOffAnswer(),
            MockServerError.RejectedToolCall);
        await Assert.ThrowsAsync<HttpRequestException>(
            () => fixture.PostAsync(ProxyFixture.Messages, StreamedCall));

        int[] statuses = [await AskAsync(fixture), await AskAsync(fixture)];

        Assert.Equal([Failed, Refused], statuses);
    }

    [Fact]
    public async Task Assert_a_good_answer_starts_the_count_of_errors_again()
    {
        await using ProxyFixture fixture = await StartAsync(
            turns: 20,
            MockServerError.RejectedToolCall,
            new TextAnswer("Done"),
            MockServerError.RejectedToolCall,
            new TextAnswer("Done"));

        int[] statuses =
        [
            await AskAsync(fixture),
            await AskAsync(fixture),
            await AskAsync(fixture),
            await AskAsync(fixture),
        ];

        Assert.Equal([Failed, (int)HttpStatusCode.OK, Failed, (int)HttpStatusCode.OK], statuses);
    }

    [Fact]
    public async Task Assert_an_answer_left_unfinished_does_not_change_the_count_of_errors()
    {
        await using ProxyFixture fixture = await StartAsync(
            turns: 20,
            MockServerError.RejectedToolCall,
            new SilentAnswer(),
            MockServerError.RejectedToolCall);

        int before = await AskAsync(fixture);
        await fixture.LeaveAfterStartAsync(ProxyFixture.Messages, StreamedCall);
        await fixture.WaitForInputAsync();
        int[] after = [await AskAsync(fixture), await AskAsync(fixture)];

        Assert.Equal(Failed, before);
        Assert.Equal([Failed, Refused], after);
    }

    [Fact]
    public async Task Assert_an_answer_past_the_answer_cap_is_broken_off_and_counts_as_an_error()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(
            new ProxyStart { AnswerLimit = 20, Answers = [new TextAnswer("Done")] });

        await Assert.ThrowsAsync<HttpRequestException>(
            () => fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall));

        Assert.True(fixture.Proxy.Usage.HasServerError);
        Assert.False(fixture.Proxy.Usage.HasAnswered);
    }

    private static Task<ProxyFixture> StartAsync(int turns, params MockAnswer[] answers) =>
        ProxyFixture.StartAsync(new ProxyStart { Cap = new AtMost(turns) { ErrorsInARow = 2 }, Answers = answers });

    private static async Task<int> AskAsync(ProxyFixture fixture) =>
        (await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall)).Status;
}
