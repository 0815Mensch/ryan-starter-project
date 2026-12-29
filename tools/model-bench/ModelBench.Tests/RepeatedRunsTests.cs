using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class RepeatedRunsTests : IDisposable
{
    private const string ResultFile = "result.json";

    private const string UnwrittenResultFile = ResultFile + ".tmp";

    private const string UsedUpWithoutReset = """{"status":"rejected"}""";

    private static readonly Setup Haiku = Setup.Parse("haiku@low");

    private static readonly Limits Limits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);

    private static readonly DateTimeOffset Reset = DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-repeats");

    private readonly StringWriter _output = new StringWriter();

    private readonly ResultStore _store;

    private readonly MockTime _time = new MockTime(Reset - TimeSpan.FromMinutes(10));

    public RepeatedRunsTests()
    {
        _store = new ResultStore(Path.Combine(_folder.Path, ResultStore.FolderName));
        MockWriterPrompt.Write(_repository.Files);
    }

    private string RunFolder => _store.RunFolder(MockRepository.TicketName, Haiku, repeat: 1, BuildPlace.Local);

    public void Dispose()
    {
        _repository.Dispose();
        _folder.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_a_finished_run_is_not_repeated()
    {
        MockSessions sessions = MockFixture("session.jsonl");

        IReadOnlyList<RunResult> first = await RunOnceAsync(sessions);
        IReadOnlyList<RunResult> second = await RunOnceAsync(sessions);

        Assert.Single(sessions.Requests);
        Assert.Equivalent(first, second, strict: true);
        Assert.Contains("Not run again", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_each_repeat_is_its_own_run()
    {
        MockSessions sessions = MockFixture("session.jsonl");

        IReadOnlyList<RunResult> results = await RunAsync(sessions, MockBuildHost.Passing, repeats: 3);

        Assert.Equal([1, 2, 3], results.Select(result => result.Repeat));
        Assert.Equal(3, sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_an_outdated_run_is_emptied_and_repeated()
    {
        MockSessions sessions = MockFixture("session.jsonl");
        RunResult outdated = Assert.Single(await RunOnceAsync(sessions));
        string stray = Path.Combine(RunFolder, "stray.txt");
        TestFile.Write(stray, "left over");
        TestFile.Write(Path.Combine(_repository.ReadTicket().Folder, "ticket.md"), "# Another fee");

        RunResult current = Assert.Single(await RunOnceAsync(sessions));

        Assert.Equal(2, sessions.Requests.Count);
        Assert.NotEqual(outdated.Key, current.Key);
        Assert.False(File.Exists(stray));
    }

    [Fact]
    public async Task Assert_unfinished_result_and_work_folders_are_emptied_first()
    {
        using TemporaryFolder writerFolder = TemporaryFolder.Create("test-writer");
        using TemporaryFolder reviewerFolder = TemporaryFolder.Create("test-reviewer");
        string[] leftovers =
        [
            Path.Combine(RunFolder, "stopped.jsonl"),
            Path.Combine(writerFolder.Path, "copy", "Fee.cs"),
            Path.Combine(reviewerFolder.Path, "copy", "Fee.cs"),
        ];
        Array.ForEach(leftovers, file => TestFile.Write(file, "left over"));
        ResultStore.RecordWorkFolder(RunFolder, writerFolder.Path);
        ResultStore.RecordWorkFolder(RunFolder, reviewerFolder.Path);
        ResultStore.RecordWorkFolder(RunFolder, Path.Combine(writerFolder.Path, "gone"));
        List<string> foundBySession = [];
        MockSessions sessions = new MockSessions(_ =>
        {
            foundBySession.AddRange(leftovers.Where(File.Exists));
            return MockSessions.ReadFixture("session.jsonl");
        });

        await RunOnceAsync(sessions);

        Assert.Single(sessions.Requests);
        Assert.Empty(foundBySession);
    }

    [Fact]
    public async Task Assert_a_killed_run_leaves_its_work_and_guard_folders_on_record()
    {
        List<string> recorded = [];
        MockSessions sessions = new MockSessions(request =>
        {
            recorded.AddRange(File.ReadAllLines(RunFolder + ".work-folders"));
            string[] used = [request.Folder, request.SettingsFile];
            Assert.Equal(recorded, used.Select(path => Path.GetFullPath(Path.Combine(path, ".."))));
            return MockSessions.ReadFixture("session.jsonl");
        });

        await RunOnceAsync(sessions);

        Assert.Equal(2, recorded.Count);
    }

    [Fact]
    public async Task Assert_a_result_is_written_whole_or_not_at_all()
    {
        RunResult earlier = Assert.Single(await RunOnceAsync(MockFixture("session.jsonl")));
        Directory.CreateDirectory(Path.Combine(RunFolder, UnwrittenResultFile));

        Assert.Throws<UnauthorizedAccessException>(() => _store.Save(earlier with { Turns = 99 }));

        Assert.True(ResultStore.TryRead(RunFolder, out RunResult? stored));
        Assert.Equal(earlier.Turns, stored.Turns);
    }

    [Fact]
    public async Task Assert_a_left_temp_file_is_no_result()
    {
        MockSessions sessions = MockFixture("session.jsonl");
        await RunOnceAsync(sessions);
        string unwritten = Path.Combine(RunFolder, UnwrittenResultFile);
        File.Move(Path.Combine(RunFolder, ResultFile), unwritten);

        await RunOnceAsync(sessions);

        Assert.Equal(2, sessions.Requests.Count);
        Assert.False(File.Exists(unwritten));
        Assert.True(ResultStore.TryRead(RunFolder, out _));
    }

    [Theory]
    [InlineData(MockSessions.ResetSeconds, 11)]
    [InlineData(MockSessions.ResetSeconds - 3600, 1)]
    public async Task Assert_a_usage_limit_waits_until_the_reset_and_repeats(long resetSeconds, int waitedMinutes)
    {
        string usedUp = $$"""{"status":"rejected","resetsAt":{{resetSeconds}}}""";

        IReadOnlyList<TimeSpan> calls = await RunLimitedOnceAsync(usedUp);

        Assert.Equal([TimeSpan.Zero, TimeSpan.FromMinutes(waitedMinutes)], calls);
        Assert.Contains("resumes at", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_an_unknown_reset_is_tried_again_after_15_minutes()
    {
        IReadOnlyList<TimeSpan> calls = await RunLimitedOnceAsync(UsedUpWithoutReset);

        Assert.Equal([TimeSpan.Zero, TimeSpan.FromMinutes(15)], calls);
    }

    [Fact]
    public async Task Assert_a_stop_ends_all_further_runs()
    {
        MockSessions sessions = MockFixture("not-logged-in.jsonl");

        IReadOnlyList<RunResult> results = await RunAsync(sessions, MockBuildHost.Passing, repeats: 3);

        Assert.Empty(results);
        Assert.Single(sessions.Requests);
        Assert.Contains("Not logged in", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_resumed_call_gets_only_the_turns_and_time_left()
    {
        CallLimits left = Limits.Left(turnsUsed: 8, timeUsed: TimeSpan.FromMinutes(2));

        Assert.Equal(new CallLimits(Turns: 12, Time: TimeSpan.FromMinutes(3)), left);
    }

    [Fact]
    public void Assert_a_session_past_its_limits_has_nothing_left()
    {
        CallLimits left = Limits.Left(turnsUsed: 25, timeUsed: TimeSpan.FromMinutes(6));

        Assert.Equal(new CallLimits(Turns: 0, Time: TimeSpan.Zero), left);
    }

    [Fact]
    public async Task Assert_a_grade_over_its_time_is_a_failed_run()
    {
        MockBuildHost host = MockBuildHost.Answering(new Ran(new TimedOut(Output: "building", Errors: "")));

        IReadOnlyList<RunResult> results = await RunAsync(MockFixture("session.jsonl"), host, repeats: 1);

        Assert.Equal(FailReason.BuildTimeLimit, Assert.Single(results).Reason);
    }

    [Fact]
    public async Task Assert_a_new_claude_version_keeps_the_key()
    {
        Finished recorded = MockSessions.ReadFixture("session.jsonl");
        Finished updated = MockSessions.Finish(
            recorded.Output.Replace("2.1.358", "2.1.999", StringComparison.Ordinal));
        RunResult earlier = Assert.Single(await RunOnceAsync(new MockSessions(_ => recorded)));
        File.Delete(Path.Combine(RunFolder, ResultFile));

        RunResult later = Assert.Single(await RunOnceAsync(new MockSessions(_ => updated)));

        Assert.NotEqual(earlier.Versions, later.Versions);
        Assert.Equal(earlier.Key, later.Key);
    }

    [Theory]
    [InlineData("haiku@low", "haiku")]
    [InlineData("haiku@low/sonnet@low", "sonnet")]
    [InlineData("haiku@low+skills", "opus")]
    [InlineData("haiku@low+skills", "sonnet")]
    public async Task Assert_the_key_takes_the_id_behind_each_name_of_the_setup(string setup, string name)
    {
        RunKey before = await CreateTicketRun(MockFixture("session.jsonl"), MockSessions.LoadModelAsync)
            .CreateKeyAsync(_repository.ReadTicket(), Setup.Parse(setup));
        Func<ModelChoice, Task<LoadedModel>> moved = model => Task.FromResult(new LoadedModel(
            model.Name == name ? "claude-newer" : MockSessions.ExactModel,
            RunInputs.ModelsOwnContext));

        RunKey after = await CreateTicketRun(MockFixture("session.jsonl"), moved)
            .CreateKeyAsync(_repository.ReadTicket(), Setup.Parse(setup));

        Assert.NotEqual(before.Shared, after.Shared);
    }

    private static MockSessions MockFixture(string name) => new MockSessions(_ => MockSessions.ReadFixture(name));

    private async Task<IReadOnlyList<TimeSpan>> RunLimitedOnceAsync(string rateLimit)
    {
        DateTimeOffset start = _time.GetUtcNow();
        List<TimeSpan> calls = [];
        Queue<Finished> outcomes = new Queue<Finished>(
            [MockSessions.FinishWithTooManyRequests(rateLimit), MockSessions.ReadFixture("session.jsonl")]);
        MockSessions sessions = new MockSessions(_ =>
        {
            calls.Add(_time.GetUtcNow() - start);
            return outcomes.Dequeue();
        });
        Assert.Single(await RunOnceAsync(sessions));
        return calls;
    }

    private Task<IReadOnlyList<RunResult>> RunOnceAsync(MockSessions sessions) =>
        RunAsync(sessions, MockBuildHost.Passing, repeats: 1);

    private Task<IReadOnlyList<RunResult>> RunAsync(MockSessions sessions, MockBuildHost host, int repeats)
    {
        RunOptions options = new RunOptions(_store, Limits, host);
        TicketRun run = new TicketRun(_repository.Files, sessions, MockSessions.LoadModelAsync, options);
        RepeatedRuns runs = new RepeatedRuns(run, options, _time, _output);
        return runs.RunAsync(_repository.ReadTicket(), Haiku, repeats);
    }

    private TicketRun CreateTicketRun(MockSessions sessions, Func<ModelChoice, Task<LoadedModel>> loadModelAsync) =>
        new TicketRun(
            _repository.Files,
            sessions,
            loadModelAsync,
            new RunOptions(_store, Limits, MockBuildHost.Passing));

    private sealed class MockTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _now += dueTime;
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
