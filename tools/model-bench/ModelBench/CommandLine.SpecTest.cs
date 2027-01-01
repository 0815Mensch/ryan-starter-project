using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench;

public sealed partial class CommandLine
{
    private async Task<ExitCode> RunSpecTestAsync(RunCommand command, RepositoryFiles files)
    {
        command = command with { Setups = [.. command.Setups.Union([Reference.SolvingSetup])] };
        RunOptions options = CreateOptions(command, files);
        using LocalModels models = new LocalModels(ModelServer);
        await ThrowIfContextTooSmallAsync(ListModels(command.Setups), models);
        await ThrowIfStartFailsAsync(command, files, options, StartCheckRequest.ListTrialSkills(command.Setups));
        ISessionRunner runner = CreateRunner(command.Setups.Any(setup => setup.HasLocalRole), models, files);
        SpecRun run = new SpecRun(files, runner, model => models.LoadAsync(model, resolveModelAsync), options);
        SpecTestCommand specTest = new SpecTestCommand(run, options, new CurrentRuns(Time, output));
        return await specTest.RunAsync(command.Setups, SelectTickets(command, files), command.Repeats);
    }
}
