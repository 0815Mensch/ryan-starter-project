using ModelBench.Running;

namespace ModelBench.Tests;

public sealed partial class RunKeyTests
{
    [Fact]
    public void Assert_a_changed_spec_outdates_a_writing_run()
    {
        RunInputs inputs = CreateInputs(Skilled);
        RunKey before = RunKey.Of(inputs);

        File.AppendAllText(inputs.Ticket.SpecFile, "One more criterion.\n");

        Assert.NotEqual(before, RunKey.Of(inputs));
    }
}
