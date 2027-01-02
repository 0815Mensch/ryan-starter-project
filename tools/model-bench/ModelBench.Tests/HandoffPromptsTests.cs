using ModelBench.Grading;
using ModelBench.Running;

namespace ModelBench.Tests;

public sealed class HandoffPromptsTests
{
    [Fact]
    public void Assert_a_passed_check_result_ends_with_exit_0()
    {
        string text = HandoffPrompts.WriteCheckResult(new CheckGrade(HasPassed: true, Log: "all tests passed\n"));

        Assert.EndsWith("\n\nexit 0\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_failed_check_result_ends_with_exit_1_not_0()
    {
        string text = HandoffPrompts.WriteCheckResult(new CheckGrade(HasPassed: false, Log: "a test failed\n"));

        Assert.EndsWith("\n\nexit 1\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("exit 0", text, StringComparison.Ordinal);
    }
}
