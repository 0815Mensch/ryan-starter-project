using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench;

public sealed partial class CommandLine
{
    private const string ReferenceSpecFlag = "--reference-spec";

    private async Task<ExitCode> CreateReferenceSpecsAsync(RunCommand command, RepositoryFiles files)
    {
        ResultStore store = new ResultStore(Path.Combine(command.ResultsFolder, ReferenceSpec.StoreFolder));
        RunOptions options = CreateOptions(command, files) with { Store = store };
        SolverSessions solvers = new SolverSessions(sessions, resolveModelAsync, Time);
        await ThrowIfStartFailsAsync(command, files, options, [Reference.SolvingSetup.WriterSkills]);
        ReferenceSpec referenceSpec = new ReferenceSpec(files, solvers, options, _output);
        bool areAllStored = await referenceSpec.CreateMissingAsync(
            SelectTickets(command, files),
            isNamed: command.TicketNames.Count > 0);
        return areAllStored ? ExitCode.Done : ExitCode.Stopped;
    }
}
