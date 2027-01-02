using ModelBench.Sandbox;

namespace ModelBench.Tests;

public sealed class SandboxSizeTests
{
    private const long BytesPerGibibyte = 1024 * 1024 * 1024;

    [Theory]
    [InlineData(1, 1)]
    [InlineData(7, 3)]
    [InlineData(16, 8)]
    public void Assert_a_sandbox_gets_half_of_the_processors_and_at_least_one(int ofComputer, int expected) =>
        Assert.Equal(expected, SandboxSize.Of(ofComputer, 16 * BytesPerGibibyte).Processors);

    [Theory]
    [InlineData(8, 4 * 1024)]
    [InlineData(24, 6 * 1024)]
    [InlineData(64, 8 * 1024)]
    public void Assert_a_sandbox_gets_a_quarter_of_the_memory_from_4_to_8_gibibytes(int ofComputer, long expected) =>
        Assert.Equal(expected, SandboxSize.Of(processors: 8, ofComputer * BytesPerGibibyte).MemoryMebibytes);
}
