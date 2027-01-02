using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class CommandLineTests
{
    [Fact]
    public async Task Assert_a_call_with_2_repeats_and_no_ticket_runs_tier_1_alone()
    {
        string[] tierOne = ["1-1-late-fee", "1-2-search", "1-3-return"];
        Array.ForEach(tierOne, ticket => MockSkills.AddSkilledTicket(_repository, ticket));

        ExitCode exitCode =
            await RunAsync("session.jsonl", "haiku+skills", "--builds", "local", "--repeats", "2");

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(2 * tierOne.Length, Store.ReadAll().Count);
    }
}
