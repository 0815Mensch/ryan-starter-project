using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

using static ModelBench.Tests.StageReportFixtures;

namespace ModelBench.Tests;

public sealed class RunRecordsTests
{
    private const string LocalWriter = "gpt-oss:20b";

    private const string RequestsFile = "requests.log";

    private const string SampledCall =
        """
        {"model":"m","max_tokens":100,"messages":[{"role":"user","content":"Mend"}],
         "temperature":0.2,"top_p":0.9,"top_k":40,
         "tools":[{"name":"Read","input_schema":{}},{"name":"Edit","input_schema":{}}]}
        """;

    private const string NamespacedCall =
        """
        {"model":"m","input":"Mend","tools":[
         {"type":"namespace","name":"shelf","tools":[{"type":"function","name":"mend","parameters":{}}]},
         {"type":"tool_search"}]}
        """;

    private static readonly TimeSpan SessionPause = TimeSpan.FromMilliseconds(50);

    [Fact]
    public async Task Assert_each_session_and_the_run_store_their_wall_time()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing)
        {
            Write = _ => Thread.Sleep(SessionPause),
        };
        run.Review = _ => Thread.Sleep(SessionPause);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal([Role.Writer, Role.Reviewer], result.SessionTimes.Select(session => session.Role));
        Assert.All(result.SessionTimes, session => Assert.True(session.Wall >= SessionPause));
        Assert.True(result.WallTime >= result.SessionTimes[0].Wall + result.SessionTimes[1].Wall);
    }

    [Fact]
    public async Task Assert_a_local_run_stores_ollamas_version_and_differing_ones_are_named()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        RunResult result = await run.RunToResultAsync();
        RunResult[] differing =
        [
            .. Runs(Wrapper.OpenCode, passed: 3).Select(made => made with { OllamaVersions = ["0.1.0"] }),
            .. Runs(Wrapper.Pi, passed: 3).Select(made => made with { OllamaVersions = ["0.2.0"] }),
        ];

        string stage = Write(Call(Wrapper.OpenCode, Wrapper.Pi), differing).Markdown;
        string report = Report.Write(ReportOf(differing));

        Assert.Equal([MockModelServer.Version], result.OllamaVersions);
        Assert.Contains("Different versions of Ollama were counted together: 0.1.0, 0.2.0.", stage);
        Assert.Equal(["0.1.0", "0.2.0"], ReportColumns.Read(report, "Ollama versions").Order());
    }

    [Fact]
    public async Task Assert_the_proxy_writes_one_line_per_request()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = async call =>
        {
            await call.AskModelAsync();
            return await call.AnswerAsync("Done.");
        };

        await run.RunToResultAsync();

        string[][] lines = ReadLog(run);
        Assert.Equal(2, lines.Length);
        Assert.All(lines, line => Assert.Equal(
            [ProxyFixture.Messages, "100", "10", "200"],
            [line[0], line[1], line[2], line[4]]));
        Assert.All(lines, line => Assert.True(long.Parse(line[3], CultureInfo.InvariantCulture) >= 0));
    }

    [Fact]
    public async Task Assert_a_refused_request_is_logged_too()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter, MockServerError.RejectedToolCall);
        run.Work = async call =>
        {
            await call.AskModelAsync();
            await call.AskModelAsync("no json");
            return await call.AnswerAsync("Done.");
        };

        await run.RunToResultAsync();

        Assert.Equal(
            [("-", "-", "500"), ("-", "-", "400"), ("100", "10", "200")],
            ReadLog(run).Select(line => (line[1], line[2], line[4])));
    }

    [Fact]
    public async Task Assert_a_stopped_run_keeps_its_request_log()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = async call =>
        {
            await run.StopServerAsync();
            return await call.AnswerAsync("Done.");
        };

        TicketRunOutcome outcome = await run.RunAsync();

        Assert.IsNotType<Stored>(outcome);
        string[] line = Assert.Single(ReadLog(run));
        Assert.Equal(["-", "-", "502"], [line[1], line[2], line[4]]);
    }

    [Fact]
    public async Task Assert_the_first_requests_api_tools_and_sampling_fields_are_stored()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = async call =>
        {
            await call.AskModelAsync(SampledCall);
            return await call.AnswerAsync("Done.");
        };

        FirstRequest? first = (await run.RunToResultAsync()).FirstRequest;

        Assert.NotNull(first);
        Assert.Equal(nameof(ModelApi.Messages), first.Api);
        Assert.Equal(["Read", "Edit"], first.Tools);
        Assert.Equal(new Sampling(Temperature: "0.2", TopP: "0.9", TopK: "40"), first.Sampling);
    }

    [Fact]
    public void Assert_the_stage_report_lists_them_per_wrapper()
    {
        FirstRequest sampled = new FirstRequest(
            nameof(ModelApi.Messages),
            ["Read", "Edit"],
            new Sampling(Temperature: "0.2", TopP: "", TopK: ""));
        FirstRequest other = sampled with { Api = nameof(ModelApi.Responses), Tools = [] };
        RunResult[] runs =
        [
            .. Runs(Wrapper.OpenCode, passed: 3).Select((made, index) => made with
            {
                FirstRequest = index == 0 ? other : sampled,
            }),
            .. Runs(Wrapper.Pi, passed: 3),
        ];

        string stage = Write(Call(Wrapper.OpenCode, Wrapper.Pi), runs).Markdown;

        Assert.Contains(
            """
            ## First requests

            - opencode: Messages API; tools Edit, Read; temperature 0.2, top_p not sent, top_k not sent
            - opencode: Responses API; tools none; temperature 0.2, top_p not sent, top_k not sent
            - pi: none recorded
            """.ReplaceLineEndings("\n"),
            stage);
    }

    [Theory]
    [InlineData(ProxyFixture.Messages, ProxyFixture.MessagesCall)]
    [InlineData(ProxyFixture.Responses, ProxyFixture.ResponsesCall)]
    public async Task Assert_the_proxy_changes_no_sampling_field(string path, string call)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();
        JsonObject sampled = Assert.IsType<JsonObject>(JsonNode.Parse(call));
        sampled["temperature"] = 0.2;
        sampled["top_p"] = 0.9;
        sampled["top_k"] = 40;

        await fixture.PostAsync(path, sampled.ToJsonString());

        JsonElement passed = fixture.LastRequest;
        Assert.Equal("0.2", passed.GetProperty("temperature").GetRawText());
        Assert.Equal("0.9", passed.GetProperty("top_p").GetRawText());
        Assert.Equal("40", passed.GetProperty("top_k").GetRawText());
    }

    [Fact]
    public async Task Assert_a_local_review_stores_what_a_run_records()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = call => call.AnswerAsync(MockReviewedRun.FindsNothing);

        ReviewTestResult result = await run.RunReviewTestAsync();

        IReadOnlyList<ReviewResult> reviews = Assert.IsType<ReviewTestResult.Done>(result).Results;
        Assert.All(reviews, review =>
        {
            SessionTime session = Assert.Single(review.SessionTimes);
            Assert.Equal(Role.Reviewer, session.Role);
            Assert.True(session.Wall > TimeSpan.Zero);
            Assert.True(review.WallTime >= session.Wall);
            Assert.Equal([MockModelServer.Version], review.OllamaVersions);
            Assert.Equal(nameof(ModelApi.Messages), review.FirstRequest?.Api);
        });
        string[] logs = Directory.GetFiles(run.ResultsFolder, RequestsFile, SearchOption.AllDirectories);
        Assert.Equal(reviews.Count, logs.Length);
        Assert.All(logs, log => Assert.Single(File.ReadAllLines(log)));
        Assert.All(
            ReportColumns.Read(await run.WriteReportAsync(), "Ollama versions"),
            cell => Assert.Equal(MockModelServer.Version, cell));
    }

    [Fact]
    public async Task Assert_a_request_still_open_when_the_session_ends_is_logged()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter, new NoAnswer());
        Task<HttpStatusCode>? open = null;
        run.Work = async call =>
        {
            open = call.AskModelAsync();
            await WaitUntilAsync(() => run.HasAskedTheModel);
            return MockWrapperCall.EndWith(MockReviewedRun.Finish(
                MockLocalRun.LocalSession,
                MockModelServer.Model,
                "Done."));
        };

        await run.RunToResultAsync();

        string[] line = Assert.Single(ReadLog(run));
        Assert.Equal(["-", "-", "499"], [line[1], line[2], line[4]]);
        await Assert.ThrowsAsync<HttpRequestException>(() => open ?? Task.CompletedTask);
    }

    [Fact]
    public async Task Assert_a_request_left_before_any_answer_is_logged_as_left()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(new NoAnswer());
        using HttpClient client = new HttpClient { BaseAddress = fixture.Proxy.Address };
        using StringContent content = new StringContent(ProxyFixture.MessagesCall, Encoding.UTF8, "application/json");
        using CancellationTokenSource leave = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        Task<HttpResponseMessage> asked = client.PostAsync(ProxyFixture.Messages, content, leave.Token);
        await WaitUntilAsync(() => fixture.Server.Requests.Count > 0);

        await leave.CancelAsync();
        await WaitUntilAsync(() => fixture.Proxy.RequestLines.Count > 0);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => asked);
        string[] line = Assert.Single(fixture.Proxy.RequestLines).Split('\t');
        Assert.Equal(["-", "-", "499"], [line[1], line[2], line[4]]);
    }

    [Fact]
    public async Task Assert_the_request_log_stays_small_however_much_a_session_asks()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();
        using HttpClient client = new HttpClient { BaseAddress = fixture.Proxy.Address };
        string longPath = ProxyFixture.Messages + new string('a', ProxyRecord.MaxPathLength);

        foreach (int number in Enumerable.Range(0, ProxyRecord.MaxRequestLines + 2))
        {
            using HttpResponseMessage answer = await client.GetAsync(longPath, TestContext.Current.CancellationToken);
        }

        IReadOnlyList<string> lines = fixture.Proxy.RequestLines;
        Assert.Equal(ProxyRecord.MaxRequestLines + 1, lines.Count);
        Assert.Equal(longPath[..ProxyRecord.MaxPathLength], lines[0].Split('\t')[0]);
        Assert.Equal("2 more requests not logged", lines[^1]);
    }

    [Fact]
    public async Task Assert_tools_of_a_namespace_and_tools_without_a_name_are_listed()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        await fixture.PostAsync(ProxyFixture.Responses, NamespacedCall);

        Assert.Equal(["shelf.mend", "tool_search"], fixture.Proxy.FirstRequest?.Tools);
    }

    private static async Task WaitUntilAsync(Func<bool> isThere)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        while (!isThere())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), limit.Token);
        }
    }

    private static ReportInputs ReportOf(IReadOnlyList<RunResult> runs) => new ReportInputs(
        runs,
        runs.DistinctBy(run => run.Ticket).ToDictionary(run => run.Ticket, run => run.Key.Ticket),
        Scores: [],
        Reviews: [],
        Matches: [],
        new CurrentCases([]));

    private static string[][] ReadLog(MockLocalRun run) =>
    [
        .. run.ReadRunFile(RequestsFile)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimEnd('\r').Split('\t')),
    ];
}
