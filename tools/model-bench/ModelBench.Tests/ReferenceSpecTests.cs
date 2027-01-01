using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ReferenceSpecTests : IDisposable
{
    private const string SpecName = $"specs/{MockRepository.TicketName}/spec.md";

    private const string TicketLine =
        $"The spec was written from the ticket in specs/{MockRepository.TicketName}/ticket.md.";

    private const string Limits =
        "Limits of a reference spec, which override the skills' spec format: write only Description, Scope and "
        + "Acceptance criteria, with no Design, Slices or Plan; name no file, class or method that neither the "
        + "ticket nor the project already has.";

    private const string NoCause = "Name no cause of the bug: the ticket gives only the symptom.";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _log = new StringWriter();

    private readonly MockSessions _sessions;

    private readonly Queue<string> _reviews = new Queue<string>();

    private MockSpecReplies _answers = new MockSpecReplies();

    private Func<SessionRequest, Finished, Finished> _alter = (_, session) => session;

    public ReferenceSpecTests()
    {
        _sessions = new MockSessions(Answer);
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
        File.Delete(_repository.ReadTicket().SpecFile);
    }

    private Ticket Ticket => _repository.ReadTicket();

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    private IEnumerable<Role> Roles => _sessions.Requests.Select(call => call.Role);

    private IEnumerable<SessionRequest> Reviewers => _sessions.Requests.Where(call => call.Role == Role.Reviewer);

    public void Dispose()
    {
        _repository.Dispose();
        _log.Dispose();
    }

    [Fact]
    public async Task Assert_a_clean_spec_is_stored_in_the_ticket_folder()
    {
        bool isDone = await CreateAsync();

        Assert.True(isDone, _log.ToString());
        Assert.Equal(MockSpecReplies.WrittenSpec, await ReadSpecAsync());
        Assert.Equal([Role.Writer, Role.Reviewer], Roles);
        Assert.All(_sessions.Requests, call => Assert.Equal(new ModelChoice("fable", "high"), call.Model));
        Assert.StartsWith(
            $"Read .claude/skills/review-pass/SKILL.md and follow it. Kind: spec. Spec: {SpecName}.\n\n{TicketLine}",
            Reviewers.Single().Prompt,
            StringComparison.Ordinal);
        Assert.Single(
            Directory.EnumerateFiles(
                Path.Combine(ResultsFolder, ReferenceSpec.StoreFolder),
                "result.json",
                SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Assert_fable_fixes_and_a_fresh_session_reviews_again()
    {
        _reviews.Enqueue(MockReviewedRun.FindsFault);

        bool isDone = await CreateAsync();

        Assert.True(isDone, _log.ToString());
        Assert.Equal([Role.Writer, Role.Reviewer, Role.Writer, Role.Reviewer], Roles);
        Assert.Contains("The fee is wrong.", _sessions.Requests[2].Prompt, StringComparison.Ordinal);
        Assert.NotEmpty(_sessions.Requests[2].ResumeId);
        Assert.All(Reviewers, call => Assert.Empty(call.ResumeId));
        Assert.All(Reviewers, call => Assert.Contains("Kind: spec.", call.Prompt, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_minor_findings_of_the_clean_review_go_back_once_before_the_spec_is_stored()
    {
        _answers = _answers with { Review = MockReviewedRun.FindsSomethingSmall };

        bool isDone = await CreateAsync();

        Assert.True(isDone, _log.ToString());
        Assert.Equal([Role.Writer, Role.Reviewer, Role.Writer], Roles);
        Assert.Contains("Fix the Minor findings.", _sessions.Requests[2].Prompt, StringComparison.Ordinal);
        Assert.Equal(MockSpecReplies.WrittenSpec + "Fixed.\n", await ReadSpecAsync());
    }

    public static TheoryData<MockSpecReplies, string, int> Refusals => new TheoryData<MockSpecReplies, string, int>
    {
        { new MockSpecReplies { Review = MockReviewedRun.FindsFault }, "review 4 ended NotClean", 4 },
        { new MockSpecReplies { Review = "No verdict." }, "review 1 ended Unreadable", 1 },
        { new MockSpecReplies { Reply = "BLOCKED a decision" }, "BLOCKED a decision", 0 },
        {
            new MockSpecReplies { FixReply = "BLOCKED a choice", Review = MockReviewedRun.FindsFault },
            "BLOCKED a choice",
            1
        },
        {
            new MockSpecReplies { FixReply = "BLOCKED a choice", Review = MockReviewedRun.FindsSomethingSmall },
            "BLOCKED a choice",
            1
        },
        { new MockSpecReplies { Spec = "" }, "the run failed: NoSpec", 0 },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Assert_4_reviews_not_clean_a_blocked_reply_or_no_file_store_nothing(
        MockSpecReplies answers,
        string why,
        int reviews)
    {
        _answers = answers;

        await AssertNothingStoredAsync(why);

        Assert.Equal(reviews, Reviewers.Count());
    }

    [Fact]
    public async Task Assert_a_hole_in_the_guard_stores_nothing()
    {
        _alter = MockOutsideRead.GotThrough;

        await Assert.ThrowsAsync<InvalidOperationException>(CreateAsync);

        Assert.False(File.Exists(Ticket.SpecFile), "No spec is stored.");
        Assert.Contains($"- {ReferenceSpec.StoreFolder}/spec-runs-local/", WriteReport(), StringComparison.Ordinal);
        Assert.Contains("## Holes in the guard, to fix", WriteReport(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_report_names_the_refused_calls_of_a_reference_spec()
    {
        _alter = (request, session) =>
            request.Role == Role.Writer ? MockOutsideRead.Refused(request, session) : session;

        await CreateAsync();

        Assert.Contains(
            $"- {ReferenceSpec.StoreFolder}/spec-runs-local/{Ticket.Name}/{Reference.SolvingSetup.FolderName}/1: "
            + MockOutsideRead.Named,
            WriteReport(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_an_existing_spec_is_never_overwritten()
    {
        await File.WriteAllTextAsync(Ticket.SpecFile, "approved", TestContext.Current.CancellationToken);

        bool isDone = await CreateAsync();

        Assert.True(isDone, _log.ToString());
        Assert.Empty(_sessions.Requests);
        Assert.Equal("approved", await ReadSpecAsync());
    }

    [Fact]
    public async Task Assert_a_later_call_for_a_ticket_without_a_spec_starts_anew()
    {
        _answers = _answers with { Review = MockReviewedRun.FindsFault };
        await CreateAsync();
        int sessions = _sessions.Requests.Count;
        _answers = _answers with { Review = MockReviewedRun.FindsNothing };

        bool isDone = await CreateAsync();

        Assert.True(isDone, _log.ToString());
        Assert.Equal(sessions + 2, _sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_the_writer_and_its_reviewers_get_the_limits_of_a_reference_spec()
    {
        await CreateAsync();

        SessionRequest writer = _sessions.Requests[0];
        Assert.Contains("Each spec reviewer's prompt also has the line", writer.Prompt, StringComparison.Ordinal);
        Assert.Contains($"\n\n{Limits}\n\n", writer.Prompt, StringComparison.Ordinal);
        Assert.Contains("to each of your review subagents", writer.Prompt, StringComparison.Ordinal);
        Assert.Contains($"\n\n{Limits}\n\n", Reviewers.Single().Prompt, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("4-1-other", false)]
    [InlineData("5-1-symptom", true)]
    public async Task Assert_only_a_tier_5_ticket_gets_the_sentence_about_the_cause(string name, bool isAsked)
    {
        MockSkills.AddSkilledTicket(_repository, name);
        Ticket ticket = Ticket.Find([name], _repository.Files.BenchFolder)[0];
        File.Delete(ticket.SpecFile);

        await CreateCommand().CreateMissingAsync([ticket]);

        Assert.Equal(2, _sessions.Requests.Count);
        Assert.All(
            _sessions.Requests,
            call => Assert.Equal(isAsked, call.Prompt.Contains(NoCause, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Assert_design_slices_and_plan_are_not_stored()
    {
        const string design = "## Design\r\nA class.\r\n````md\r\n```\r\nx\r\n```\r\n## inside\r\n````\r\n"
            + "````md\r\n```\r\n## other\r\n````\r\n"
            + "```sh\r\n# run it\r\n```\r\n```dotnet test``` runs it.\r\n### Parts\r\nMore.\r\n";
        const string rest = "## Scope\r\nThe fee.\r\n## Slices\r\n- one\r\n"
            + "## Acceptance criteria\r\n- [ ] 1. It is 50.\r\n```text\r\n50\r\n```\r\n## Plan\r\nSteps.\r\n";
        _answers = _answers with { Spec = "# Late fee\r\n\r\n## Description\r\nThe fee.\r\n\r\n" + design + rest };

        await CreateAsync();

        Assert.Equal(
            "# Late fee\n\n## Description\nThe fee.\n\n## Scope\nThe fee.\n## Acceptance criteria\n"
            + "- [ ] 1. It is 50.\n```text\n50\n```\n",
            await ReadSpecAsync());
    }

    [Fact]
    public async Task Assert_the_command_stops_when_one_ticket_of_several_stores_no_spec()
    {
        const string secondName = "4-1-other";
        Ticket first = Ticket;
        MockSkills.AddSkilledTicket(_repository, secondName);
        Ticket second = Ticket.Find([secondName], _repository.Files.BenchFolder)[0];
        File.Delete(second.SpecFile);
        for (int round = 0; round < ReviewLoop.ReferenceMaxReviews; round++)
        {
            _reviews.Enqueue(MockReviewedRun.FindsFault);
        }

        ExitCode exitCode = await CreateCommandLine(new MockStartCheck()).RunAsync(
            ["--reference-spec", "--ticket", first.Name, "--ticket", secondName, "--builds", "local"],
            _repository.Files.ProjectFolder);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.False(File.Exists(first.SpecFile), "The first ticket stores no spec.");
        Assert.True(File.Exists(second.SpecFile), _log.ToString());
        Assert.Equal(
            2,
            Directory.EnumerateFiles(
                Path.Combine(ResultsFolder, ReferenceSpec.StoreFolder),
                "result.json",
                SearchOption.AllDirectories).Count());
    }

    [Fact]
    public async Task Assert_the_start_check_runs_for_a_ticket_that_has_no_spec_yet()
    {
        MockStartCheck check = new MockStartCheck { Failure = "The start check failed." };

        ExitCode exitCode = await CreateCommandLine(check).RunAsync(
            ["--reference-spec", "--builds", "local"],
            _repository.Files.ProjectFolder);

        Assert.Equal(ExitCode.Stopped, exitCode);
        StartCheckRequest request = Assert.Single(check.Requests);
        Assert.Equal([SkillSet.Full], request.TrialSkills);
        Assert.Empty(_sessions.Requests);
        Assert.DoesNotContain("no approved spec", _log.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("takes no setup", "--reference-spec", "haiku+skills")]
    [InlineData("cannot be used together", "--reference-spec", "--reference")]
    public void Assert_a_wrong_reference_spec_call_is_refused(string why, params string[] arguments)
    {
        FormatException refusal =
            Assert.Throws<FormatException>(() => CommandLine.Parse(arguments, _repository.Files));

        Assert.Contains(why, refusal.Message, StringComparison.Ordinal);
    }

    private async Task AssertNothingStoredAsync(string why)
    {
        bool isDone = await CreateAsync();

        Assert.False(isDone, _log.ToString());
        Assert.False(File.Exists(Ticket.SpecFile), "No spec is stored.");
        Assert.Contains("a person has to look", _log.ToString(), StringComparison.Ordinal);
        Assert.Contains(why, _log.ToString(), StringComparison.Ordinal);
    }

    private CommandLine CreateCommandLine(MockStartCheck check) =>
        new CommandLine(_sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), _log)
        {
            StartCheck = check,
        };

    private Task<string> ReadSpecAsync() =>
        File.ReadAllTextAsync(Ticket.SpecFile, TestContext.Current.CancellationToken);

    private string WriteReport() => Report.Write(ReportInputs.Read(_repository.Files, ResultsFolder));

    private Task<bool> CreateAsync() => CreateCommand().CreateMissingAsync([Ticket]);

    private ReferenceSpec CreateCommand()
    {
        ResultStore store = new ResultStore(Path.Combine(ResultsFolder, ReferenceSpec.StoreFolder));
        RunOptions options = new RunOptions(store, MockReviewedRun.UsualLimits, MockBuildHost.Passing);
        SolverSessions solvers = new SolverSessions(
            _sessions,
            model => Task.FromResult(MockReviewedRun.CreateModelId(model.Name)),
            new MockTime(DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds)));
        return new ReferenceSpec(_repository.Files, solvers, options, _log);
    }

    private Finished Answer(SessionRequest request) =>
        _alter(request, request.Role == Role.Writer ? AnswerAsWriter(request) : AnswerAsReviewer(request));

    private Finished AnswerAsWriter(SessionRequest request)
    {
        bool isFix = request.ResumeId.Length > 0;
        string name = Directory.EnumerateDirectories(Path.Combine(request.Folder, "specs")).Single();
        string file = Path.Combine(name, "spec.md");
        TestFile.Write(file, isFix ? File.ReadAllText(file) + "Fixed.\n" : _answers.Spec);
        return MockReviewedRun.Finish(
            session: MockReviewedRun.WriterSession,
            model: request.ExactModel,
            reply: isFix ? _answers.FixReply : _answers.Reply);
    }

    private Finished AnswerAsReviewer(SessionRequest request) =>
        MockReviewedRun.Finish(
            session: "review",
            model: request.ExactModel,
            reply: _reviews.TryDequeue(out string? review) ? review : _answers.Review);
}
