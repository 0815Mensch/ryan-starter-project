using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SkilledSetupTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    public void Dispose() => _repository.Dispose();

    [Theory]
    [InlineData("haiku+skills", "--builds", "bwrap")]
    [InlineData("--builds", "bwrap", "haiku/opus+skills")]
    public void Assert_skills_stay_refused_with_bubblewrap(params string[] arguments)
    {
        FormatException refusal =
            Assert.Throws<FormatException>(() => CommandLine.Parse(arguments, _repository.Files));

        Assert.Contains(
            "Not possible with --builds bwrap: a setup with skills",
            refusal.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_setup_with_skills_can_be_asked_for() =>
        Assert.True(Assert.Single(CommandLine.Parse(["haiku+skills"], _repository.Files).Setups).UsesSkills);

    [Fact]
    public void Assert_a_reference_can_be_asked_for() =>
        Assert.Equal(BenchTask.Reference, CommandLine.Parse(["--reference"], _repository.Files).Task);
}
