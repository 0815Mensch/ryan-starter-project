using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench;

public sealed record RunCommand(
    IReadOnlyList<Setup> Setups,
    IReadOnlyList<string> TicketNames,
    int Repeats,
    Limits Limits,
    BuildPlace Builds,
    string ResultsFolder,
    BenchTask Task);

public enum BenchTask
{
    Runs,
    SelfTest,
    Report,
    Regrade,
    Judge,
    Reference,
    ReferenceSpec,
    SpecTest,
    Pack,
}

public enum ExitCode
{
    Done,
    Stopped,
    WrongCall,
}
