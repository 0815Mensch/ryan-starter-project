using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class MachineTroubleTests
{
    [Theory]
    [InlineData(137, "")]
    [InlineData(143, "")]
    [InlineData(1, "check: line 5: 4242 Killed dotnet test")]
    [InlineData(1, "A test session start event was received without a corresponding test session end.")]
    [InlineData(1, "error MSB4166: Child node \"2\" exited prematurely.")]
    [InlineData(1, "Fee.dll: No space left on device")]
    [InlineData(1, "There is not enough space on the disk.")]
    [InlineData(1, "Out of memory.")]
    [InlineData(1, "Unhandled exception. System.OutOfMemoryException")]
    [InlineData(1, "Insufficient memory to continue the execution of the program.")]
    [InlineData(1, "fork: Cannot allocate memory")]
    [InlineData(1, "The paging file is too small for this operation to complete.")]
    public void Assert_a_failed_build_with_a_sign_of_the_computer_shows_trouble(int exitCode, string sign)
    {
        Assert.True(MachineTrouble.ShowsIn(Finish(exitCode, output: sign)));
        Assert.True(MachineTrouble.ShowsIn(Finish(exitCode, output: "", errors: sign)));
    }

    [Theory]
    [InlineData(0, "Killed")]
    [InlineData(1, "error CS1002: ; expected")]
    [InlineData(2, "Assert.Equal() Failure")]
    public void Assert_a_passed_build_and_a_plain_failure_show_no_trouble(int exitCode, string output) =>
        Assert.False(MachineTrouble.ShowsIn(Finish(exitCode, output)));

    [Fact]
    public void Assert_a_failed_build_the_host_warned_about_shows_trouble()
    {
        Ran failed = Finish(exitCode: 1, output: "");

        Assert.True(MachineTrouble.ShowsIn(failed with { Warning = "A program of the build is still running." }));
    }

    [Fact]
    public void Assert_a_full_drive_shows_trouble_and_the_limits_of_a_build_do_not()
    {
        Assert.True(MachineTrouble.ShowsIn(new Ran(new FilledDisk(Output: "", Errors: ""))));
        Assert.False(MachineTrouble.ShowsIn(new Ran(new TimedOut(Output: "Killed", Errors: ""))));
        Assert.False(MachineTrouble.ShowsIn(new Ran(new OverOutputLimit(Output: "Killed", Errors: ""))));
    }

    private static Ran Finish(int exitCode, string output, string errors = "") =>
        new Ran(new Finished(exitCode, output, errors));
}
