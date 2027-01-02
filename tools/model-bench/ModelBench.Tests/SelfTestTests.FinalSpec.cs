using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class SelfTestTests
{
    [Fact]
    public async Task Assert_the_self_test_refuses_review_cases_without_a_finalized_spec()
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        File.Delete(ticket.FinalSpecFile);

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady("there is no final-spec.md", result);
    }

    [Theory]
    [InlineData("## Scope\n", "## Scope")]
    [InlineData("# Approved spec of the late fee\n", "is not finalized")]
    public async Task Assert_the_self_test_refuses_review_cases_with_a_bad_finalized_spec(
        string text,
        string why)
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        TestFile.Write(ticket.FinalSpecFile, text);

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady(why, result);
    }
}
