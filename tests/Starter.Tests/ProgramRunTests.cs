using System.Diagnostics;

namespace Starter.Tests;

public sealed class ProgramRunTests
{
    private const int LongInputLines = 20_000;

    private const int UnreadCharacters = 1_000_000;

    [Fact]
    public void Assert_long_input_and_long_output_do_not_block_each_other()
    {
        string input = string.Concat(Enumerable.Repeat("no-such-object\n", LongInputLines));

        ProgramRun run = ProgramRun.Start(AskForObjects(), input);

        Assert.Equal(LongInputLines, run.Output.Count(character => character == '\n'));
    }

    [Fact]
    public void Assert_a_program_given_no_input_sees_an_empty_one()
    {
        ProgramRun run = ProgramRun.Start(AskForObjects());

        Assert.Empty(run.Output);
    }

    [Fact]
    public void Assert_a_program_that_leaves_its_input_unread_keeps_its_result()
    {
        ProcessStartInfo start = new ProcessStartInfo("git", ["--version"]);

        ProgramRun run = ProgramRun.Start(start, input: new string('x', UnreadCharacters));

        Assert.Equal(0, run.ExitCode);
    }

    private static ProcessStartInfo AskForObjects() =>
        new ProcessStartInfo("git", ["cat-file", "--batch-check"]) { WorkingDirectory = Repository.FindRoot() };
}
