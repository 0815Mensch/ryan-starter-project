using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using ModelBench.Local;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ModelProxyLimitTests
{
    private const string HeadersOnly = "POST /v1/messages HTTP/1.1\r\nHost: localhost\r\nContent-Length: 1000\r\n\r\n";

    private const int MoreThanAtOnce = ProxySettings.RequestsAtOnce + 2;

    private static readonly TimeSpan TimeToArrive = TimeSpan.FromMilliseconds(300);

    [Fact]
    public async Task Assert_a_request_above_the_limit_is_not_passed_on_and_ends_the_session()
    {
        int length = ProxyFixture.MessagesCall.Length;
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(new ProxyStart { RequestLimit = length });

        ProxyAnswer fitting = await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        ProxyAnswer larger = await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall + " ");

        Assert.Equal((int)HttpStatusCode.OK, fitting.Status);
        Assert.Equal((int)HttpStatusCode.BadRequest, larger.Status);
        Assert.Single(fixture.Server.Requests);
        Assert.Equal(ProxyStop.ContextLimit, fixture.Proxy.Usage.Stop);
    }

    [Fact]
    public async Task Assert_a_request_after_the_cap_is_refused_before_its_body_arrives()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(new ProxyStart { Cap = new AtMost(0) });
        using TcpClient client = await ConnectAsync(fixture);
        await client.GetStream().WriteAsync(
            Encoding.ASCII.GetBytes(HeadersOnly),
            TestContext.Current.CancellationToken);

        using StreamReader reader = new StreamReader(client.GetStream());
        string? status = await reader.ReadLineAsync(TestContext.Current.CancellationToken)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal("HTTP/1.1 400 Bad Request", status);
    }

    [Fact]
    public async Task Assert_only_so_many_requests_are_read_and_passed_on_at_once()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(
            new ProxyStart { Answers = [.. Enumerable.Repeat(new NoAnswer(), MoreThanAtOnce)] });

        List<Task<ProxyAnswer>> waiting =
        [
            .. Enumerable.Range(0, MoreThanAtOnce)
                .Select(_ => fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall)),
        ];
        await Wait.PollAsync(() => fixture.Server.Requests.Count >= ProxySettings.RequestsAtOnce);
        await Task.Delay(TimeToArrive, TestContext.Current.CancellationToken);

        Assert.Equal(ProxySettings.RequestsAtOnce, fixture.Server.Requests.Count);
        Assert.DoesNotContain(waiting, request => request.IsCompleted);
    }

    [Fact]
    public async Task Assert_a_connection_above_the_limit_is_closed()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();
        List<TcpClient> open = [];
        try
        {
            for (int number = 0; number < ProxySettings.MaxConnections; number++)
            {
                open.Add(await ConnectAsync(fixture));
            }

            using TcpClient above = await ConnectAsync(fixture);

            Assert.True(await IsClosedAsync(above));
            Assert.Contains("200 OK", await AskForHealthAsync(open[^1]), StringComparison.Ordinal);
        }
        finally
        {
            open.ForEach(client => client.Dispose());
        }
    }

    [Fact]
    public async Task Assert_a_session_is_recorded_with_at_most_so_many_reviews()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();
        IEnumerable<string> kinds = Enumerable.Range(0, ProxySettings.MaxReviews + 1)
            .Select(number => $"code. Number: {number}");

        await fixture.PostAsync(ProxyFixture.Messages, AskForReviews(kinds));

        Assert.Equal(ProxySettings.MaxReviews, fixture.Proxy.Reviews.Count);
    }

    [Fact]
    public async Task Assert_the_kind_of_a_review_is_recorded_with_at_most_twenty_letters()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        await fixture.PostAsync(ProxyFixture.Messages, AskForReviews([new string('k', 1000)]));

        Assert.Equal(new string('k', 20), Assert.Single(fixture.Proxy.Reviews).Kind);
    }

    private static string AskForReviews(IEnumerable<string> kinds) => JsonSerializer.Serialize(new
    {
        messages = kinds.Select(kind => new
        {
            role = "user",
            content = $"Read .claude/skills/review-pass/SKILL.md and follow it. Kind: {kind}",
        }),
    });

    private static async Task<TcpClient> ConnectAsync(ProxyFixture fixture)
    {
        TcpClient client = new TcpClient();
        await client.ConnectAsync(
            fixture.Proxy.Address.Host,
            fixture.Proxy.Address.Port,
            TestContext.Current.CancellationToken);
        return client;
    }

    private static async Task<bool> IsClosedAsync(TcpClient client)
    {
        try
        {
            int length = await client.GetStream()
                .ReadAsync(new byte[1], TestContext.Current.CancellationToken)
                .AsTask()
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            return length == 0;
        }
        catch (IOException)
        {
            return true;
        }
    }

    private static async Task<string?> AskForHealthAsync(TcpClient client)
    {
        await client.GetStream().WriteAsync(
            "GET /health HTTP/1.1\r\nHost: localhost\r\n\r\n"u8.ToArray(),
            TestContext.Current.CancellationToken);
        using StreamReader reader = new StreamReader(client.GetStream());
        return await reader.ReadLineAsync(TestContext.Current.CancellationToken);
    }
}
