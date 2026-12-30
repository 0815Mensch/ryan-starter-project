using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class RunKeyTests
{
    [Fact]
    public void Assert_the_key_of_a_run_with_skills_holds_the_instructions_the_copy_gets()
    {
        RunKey skilled = RunKey.Of(CreateInputs(Skilled));
        RunKey bare = RunKey.Of(CreateInputs(Bare));

        string Edited(string from, string to) =>
            MockRepository.Instructions.Replace(from, to, StringComparison.Ordinal);

        WriteRootFile("AGENTS.md", Edited(MockRepository.FirstSessionBullet, "- Changed."));
        Assert.Equal(skilled, RunKey.Of(CreateInputs(Skilled)));

        WriteRootFile("AGENTS.md", Edited("like the project says", "like the team says"));
        Assert.Equal(skilled, RunKey.Of(CreateInputs(Skilled)));

        WriteRootFile("AGENTS.md", Edited("For any", "For every"));
        Assert.NotEqual(skilled, RunKey.Of(CreateInputs(Skilled)));
        Assert.Equal(bare, RunKey.Of(CreateInputs(Bare)));
    }
}
