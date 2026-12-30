using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SkilledSetupTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    public void Dispose() => _repository.Dispose();

    [Theory]
    [InlineData("haiku+skills", "--builds", "bwrap")]
    [InlineData("--builds", "bwrap", "haiku+skills")]
    public void Assert_a_session_with_skills_is_allowed_with_bwrap(params string[] arguments)
    {
        RunCommand command = CommandLine.Parse(arguments, _repository.Files);

        Assert.Equal(BuildPlace.Bubblewrap, command.Builds);
        Assert.True(Assert.Single(command.Setups).UsesSkills);
    }

    [Fact]
    public void Assert_a_setup_with_skills_can_be_asked_for() =>
        Assert.True(Assert.Single(CommandLine.Parse(["haiku+skills"], _repository.Files).Setups).UsesSkills);

    [Fact]
    public void Assert_a_reference_can_be_asked_for() =>
        Assert.Equal(BenchTask.Reference, CommandLine.Parse(["--reference"], _repository.Files).Task);
}
