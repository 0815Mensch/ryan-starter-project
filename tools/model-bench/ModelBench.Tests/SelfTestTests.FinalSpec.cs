using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class SelfTestTests
{
    [Theory]
    [InlineData("", "there is no final-spec.md")]
    [InlineData("## Scope\n", "## Scope")]
    [InlineData("# Approved spec of the late fee\n", "is not finalized")]
    public async Task Assert_the_self_test_refuses_review_cases_without_a_good_finalized_spec(
        string text,
        string why)
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        File.Delete(ticket.FinalSpecFile);
        if (text.Length > 0)
        {
            TestFile.Write(ticket.FinalSpecFile, text);
        }

        SelfTestResult result = await CreateSelfTest(new MockTicketBuilds()).RunAsync(ticket);

        AssertNotReady(why, result);
    }
}
