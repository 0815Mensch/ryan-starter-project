using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class SelfTestTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _log = new StringWriter();

    public static TheoryData<string> BenchTickets =>
    [
        "1-1-due-day-fee",
        "1-2-search-capitals",
        "1-3-returned-tool",
        "2-1-opening-hours",
        "2-2-closed-days",
        "2-3-grace-and-cap",
        "3-1-tool-condition",
        "3-2-member-discount",
        "3-3-loan-limit",
        "4-1-reservation-queue",
        "4-2-safe-save",
        "4-3-reminders",
        "5-1-charged-twice",
        "5-2-reservations-vanish",
        "5-3-overdue-midnight",
    ];

    public void Dispose()
    {
        _repository.Dispose();
        _log.Dispose();
    }

    [Fact]
    public async Task Assert_a_ready_ticket_has_passed_five_times_on_its_reference()
    {
        MockTicketBuilds builds = new MockTicketBuilds();

        SelfTestResult result = await RunAsync(builds);

        Assert.Equal(new ModelBench.Authoring.Ready(FailedBy.Assertion), result);
        Assert.Empty(builds.HiddenOnReference);
    }

    [Theory]
    [InlineData("CS0103")]
    [InlineData("CS0117")]
    [InlineData("CS0234")]
    [InlineData("CS0246")]
    [InlineData("CS0426")]
    [InlineData("CS1061")]
    [InlineData("CS1501")]
    [InlineData("CS1729")]
    [InlineData("CS1739")]
    [InlineData("CS7036")]
    public async Task Assert_a_missing_member_error_on_the_start_counts_as_missing_member(string errorCode)
    {
        MockTicketBuilds builds = new MockTicketBuilds
        {
            HiddenOnStart = MockTicketBuilds.CreateFailedBuild(errorCode),
        };

        Assert.Equal(new ModelBench.Authoring.Ready(FailedBy.MissingMember), await RunAsync(builds));
    }

    [Fact]
    public async Task Assert_a_start_that_fails_the_check_is_not_ready()
    {
        MockTicketBuilds builds = new MockTicketBuilds { CheckOfStart = MockTicketBuilds.CreateFailedBuild("IDE0011") };

        AssertNotReady("fails the check", await RunAsync(builds));
        Assert.Contains("IDE0011", _log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_hidden_tests_that_pass_on_the_start_are_not_ready()
    {
        MockTicketBuilds builds = new MockTicketBuilds { HiddenOnStart = MockTicketBuilds.Passed };

        AssertNotReady("pass on the start", await RunAsync(builds));
    }

    [Theory]
    [InlineData("CS0029", "CS0029")]
    [InlineData("CS0029", "CS1061", "CS0029")]
    [InlineData("NU1101", "NU1101")]
    public async Task Assert_another_build_error_on_the_start_is_not_ready(string named, params string[] errorCodes)
    {
        MockTicketBuilds builds = new MockTicketBuilds
        {
            HiddenOnStart = MockTicketBuilds.CreateFailedBuild(errorCodes),
        };

        AssertNotReady($"do not build on the start: {named}", await RunAsync(builds));
    }

    [Fact]
    public async Task Assert_a_start_without_a_failing_test_or_compile_error_is_not_ready()
    {
        MockTicketBuilds builds = new MockTicketBuilds { HiddenOnStart = MockTicketBuilds.CreateFailedBuild() };

        AssertNotReady("neither", await RunAsync(builds));
    }

    [Fact]
    public async Task Assert_a_start_that_hits_the_time_limit_is_not_ready()
    {
        MockTicketBuilds builds = new MockTicketBuilds { HiddenOnStart = MockTicketBuilds.Hanging };

        AssertNotReady("time limit", await RunAsync(builds));
    }

    [Fact]
    public async Task Assert_a_flaky_reference_is_not_ready()
    {
        MockTicketBuilds builds = new MockTicketBuilds();
        builds.FailLastReferenceRun();

        AssertNotReady("failed run 5 of 5", await RunAsync(builds));
    }

    [Fact]
    public async Task Assert_a_reference_that_breaks_the_check_is_not_ready()
    {
        MockTicketBuilds builds = new MockTicketBuilds
        {
            CheckOfReference = MockTicketBuilds.CreateFailedBuild("IDE0011"),
        };

        AssertNotReady("failed run 1 of 5: CheckFailed", await RunAsync(builds));
    }

    [Fact]
    public async Task Assert_one_ticket_that_is_not_ready_fails_the_whole_run_before_a_ready_one()
    {
        _repository.AddTicketWithoutReference("1-1-unsolved");

        bool areReady = await CreateSelfTest(new MockTicketBuilds())
            .AreReadyAsync(Ticket.ReadAll(_repository.Files.BenchFolder));

        Assert.False(areReady);
        Assert.Contains("1-1-unsolved: Not ready: no reference", _log.ToString(), StringComparison.Ordinal);
        Assert.Contains($"{MockRepository.TicketName}: Ready", _log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_missing_reference_is_not_ready()
    {
        File.Delete(_repository.ReadTicket().ReferenceDiff);

        AssertNotReady("no reference", await RunAsync(new MockTicketBuilds()));
    }

    [Fact]
    public async Task Assert_a_reference_that_does_not_apply_is_not_ready()
    {
        TestFile.Write(_repository.ReadTicket().ReferenceDiff, "not a diff\n");

        AssertNotReady("does not apply", await RunAsync(new MockTicketBuilds()));
    }

    [Fact]
    public async Task Assert_a_ticket_with_good_planted_changes_is_ready()
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        Assert.Equal(new ModelBench.Authoring.Ready(FailedBy.Assertion), result);
    }

    [Theory]
    [MemberData(nameof(BenchTickets))]
    public async Task Assert_a_ticket_of_every_tier_is_not_ready_without_review_cases(string name)
    {
        _repository.AddTicket(name);
        Ticket ticket = Assert.Single(Ticket.Find([name], _repository.Files.BenchFolder));

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("planted-1 and planted-2", result);
    }

    [Theory]
    [InlineData("planted-1.diff")]
    [InlineData("planted-1.md")]
    [InlineData("planted-2.diff")]
    [InlineData("planted-2.md")]
    public async Task Assert_the_self_test_rejects_a_review_ticket_without_both_planted_changes(string missing)
    {
        string name = ReviewTickets.Names[0];
        _repository.AddTicket(name);
        Ticket ticket = _repository.AddPlantedChanges(name);
        File.Delete(Path.Combine(ticket.Folder, missing));

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("planted-1 and planted-2", result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("One thing.\nAnother thing.\n")]
    public async Task Assert_the_self_test_rejects_a_planted_change_without_exactly_one_line(string text)
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        TestFile.Write(Path.Combine(ticket.Folder, "planted-2.md"), text);

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("one line", result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Assert_the_self_test_rejects_a_planted_case_that_fails_no_hidden_test(int exitCode)
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        MockTicketBuilds builds = new MockTicketBuilds
        {
            HiddenOnPlanted = new Finished(ExitCode: exitCode, Output: "", Errors: ""),
        };

        SelfTestResult result = await CreateSelfTest(builds).RunAsync(ticket);

        AssertNotReady("case planted-1 fails no hidden test", result);
    }

    [Fact]
    public async Task Assert_the_self_test_rejects_a_case_that_fails_the_check()
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        MockTicketBuilds builds = new MockTicketBuilds
        {
            CheckOfPlanted = MockTicketBuilds.CreateFailedBuild("IDE0011"),
        };

        SelfTestResult result = await CreateSelfTest(builds).RunAsync(ticket);

        AssertNotReady("case planted-1 fails the check", result);
        Assert.Contains("IDE0011", _log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_self_test_rejects_a_case_that_hits_the_time_limit()
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        MockTicketBuilds builds = new MockTicketBuilds { HiddenOnPlanted = MockTicketBuilds.Hanging };

        SelfTestResult result = await CreateSelfTest(builds).RunAsync(ticket);

        AssertNotReady("case planted-1 hit its time limit", result);
    }

    [Fact]
    public async Task Assert_the_self_test_rejects_a_case_that_does_not_apply()
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        TestFile.Write(Path.Combine(ticket.Folder, "planted-2.diff"), "not a diff\n");

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("case planted-2 does not apply", result);
    }

    [Fact]
    public async Task Assert_a_ticket_with_good_planted_specs_is_ready()
    {
        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(AddPlantedSpecs());

        Assert.Equal(new ModelBench.Authoring.Ready(FailedBy.Assertion), result);
    }

    [Theory]
    [InlineData("spec-planted-2.diff", "not a diff\n", "spec case planted-2 does not apply")]
    [InlineData("spec-planted-2.md", "One thing.\nAnother thing.\n", "one line")]
    public async Task Assert_the_self_test_refuses_a_diff_that_does_not_apply_or_a_line_of_two(
        string file,
        string text,
        string reason)
    {
        Ticket ticket = AddPlantedSpecs();
        TestFile.Write(Path.Combine(ticket.Folder, file), text);

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady(reason, result);
    }

    [Fact]
    public async Task Assert_the_self_test_notices_a_changed_approved_spec()
    {
        Ticket ticket = AddPlantedSpecs();
        TestFile.Write(ticket.SpecFile, "# Approved spec of another fee\n");

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("spec case planted-1 does not apply", result);
    }

    [Theory]
    [InlineData("spec-planted-1.diff")]
    [InlineData("spec-planted-1.md")]
    [InlineData("spec-planted-2.diff")]
    [InlineData("spec-planted-2.md")]
    public async Task Assert_the_self_test_rejects_planted_specs_with_a_file_missing(string missing)
    {
        Ticket ticket = AddPlantedSpecs();
        File.Delete(Path.Combine(ticket.Folder, missing));

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("spec-planted-1 and spec-planted-2", result);
    }

    [Fact]
    public async Task Assert_the_self_test_rejects_a_spec_diff_that_leaves_the_spec_as_it_is()
    {
        Ticket ticket = AddPlantedSpecs();
        File.Copy(ticket.ReferenceDiff, Path.Combine(ticket.Folder, "spec-planted-2.diff"), overwrite: true);

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("spec case planted-2 leaves the approved spec as it is", result);
    }

    [Fact]
    public async Task Assert_the_self_test_rejects_planted_specs_without_an_approved_spec()
    {
        Ticket ticket = AddPlantedSpecs();
        File.Delete(ticket.SpecFile);

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("approved spec", result);
    }

    [Theory]
    [MemberData(nameof(BenchTickets))]
    public async Task Assert_a_review_ticket_without_planted_specs_is_not_ready(string name)
    {
        _repository.AddTicket(name);
        Ticket ticket = _repository.AddPlantedChanges(name);

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("spec-planted-1 and spec-planted-2", result);
    }

    private static void AssertNotReady(string reason, SelfTestResult result) =>
        Assert.Contains(reason, Assert.IsType<NotReady>(result).Why, StringComparison.Ordinal);

    private Ticket AddPlantedSpecs()
    {
        Ticket ticket = _repository.ReadTicket();
        MockPlantedSpecs.Write(ticket);
        return ticket;
    }

    private SelfTest CreateSelfTest(MockTicketBuilds builds) =>
        new SelfTest(_repository.Files, builds.Host, GraderFixture.Generous, _log);

    private Task<SelfTestResult> RunAsync(MockTicketBuilds builds) =>
        CreateSelfTest(builds).RunAsync(_repository.ReadTicket());
}
