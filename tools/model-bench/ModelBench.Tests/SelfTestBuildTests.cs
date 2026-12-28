using ModelBench.Authoring;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[Collection(BuildTests.Name)]
public sealed class SelfTestBuildTests(GraderFixture repository) : IClassFixture<GraderFixture>
{
    private const string HiddenTestFile = "tests/Toolshed.Tests/Hidden/HiddenTests.cs";

    [Theory]
    [InlineData(FailedBy.Assertion, "Assert.Equal(51, Fee.Cents + Fee.CountNotes());")]
    [InlineData(FailedBy.MissingMember, "Assert.Equal(50, Fee.Total());")]
    public async Task Assert_a_good_ticket_is_ready_and_names_how_it_fails(FailedBy failsBy, string assertion)
    {
        TestFile.Write(
            Path.Combine(repository.Ticket.HiddenFolder, HiddenTestFile),
            MockProject.CreateTestClass("HiddenTests", assertion));
        string[] mendedWithTotal = MockDiff.ChangeCents(
            from: MockRepository.StartLine,
            lineAfter: "",
            MockRepository.ProjectLine,
            "    public static int Total() => Cents;");
        TestFile.Write(repository.Ticket.ReferenceDiff, string.Join('\n', mendedWithTotal) + "\n");
        using StringWriter log = new StringWriter();
        SelfTest selfTest = new SelfTest(
            repository.Files,
            MockTicketBuilds.BuildingOnlyTheStart,
            GraderFixture.Generous,
            log);

        SelfTestResult result = await selfTest.RunAsync(repository.Ticket);

        Assert.True(result == new Ready(failsBy), $"{result.Summary}\n{log}");
    }
}
