using ModelBench.Authoring;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SelfTestTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _log = new StringWriter();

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

        Assert.Equal(new Ready(FailedBy.Assertion), result);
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
        MockTicketBuilds builds = new MockTicketBuilds { HiddenOnStart = MockTicketBuilds.BuildFailed(errorCode) };

        Assert.Equal(new Ready(FailedBy.MissingMember), await RunAsync(builds));
    }

    [Fact]
    public async Task Assert_a_start_that_fails_the_check_is_not_ready()
    {
        MockTicketBuilds builds = new MockTicketBuilds { CheckOfStart = MockTicketBuilds.BuildFailed("IDE0011") };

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
        MockTicketBuilds builds = new MockTicketBuilds { HiddenOnStart = MockTicketBuilds.BuildFailed(errorCodes) };

        AssertNotReady($"do not build on the start: {named}", await RunAsync(builds));
    }

    [Fact]
    public async Task Assert_a_start_without_a_failing_test_or_compile_error_is_not_ready()
    {
        MockTicketBuilds builds = new MockTicketBuilds { HiddenOnStart = MockTicketBuilds.BuildFailed() };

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

    private static void AssertNotReady(string reason, SelfTestResult result) =>
        Assert.Contains(reason, Assert.IsType<NotReady>(result).Why, StringComparison.Ordinal);

    private Task<SelfTestResult> RunAsync(MockTicketBuilds builds) =>
        new SelfTest(_repository.Files, builds.Host, GraderFixture.Generous, _log).RunAsync(_repository.ReadTicket());
}
