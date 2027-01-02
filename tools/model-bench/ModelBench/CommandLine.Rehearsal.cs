using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench;

public sealed partial class CommandLine
{
    private async Task<ExitCode> RehearseAsync(RehearsalCall call, RepositoryFiles files)
    {
        RunCommand command = ParseArguments(call.Options, files, RehearsalPlan.ShortLimits);
        string ticketName = command.TicketNames is [string named] ? named : RehearsalCall.DefaultTicket;
        Ticket ticket = Ticket.Find([ticketName], files.BenchFolder)[0];
        string resultsFolder = Path.Combine(command.ResultsFolder, RehearsalPlan.StoreFolder);
        RunCommand apart = command with { ResultsFolder = resultsFolder };
        Rehearsal rehearsal =
            new Rehearsal(new RehearsalPlan(call.Model, ticket, command.Limits, resultsFolder), _output);
        if (call.IsListOnly)
        {
            await rehearsal.ListAsync();
            return ExitCode.Done;
        }

        RunOptions options = CreateOptions(apart, files);
        using LocalModels models = new LocalModels(ModelServer);
        await ThrowIfContextTooSmallAsync([call.Model], models);
        ISessionRunner runner = CreateRunner(hasLocalModel: true, models, files);
        TicketRun run =
            new TicketRun(files, runner, model => models.LoadAsync(model, resolveModelAsync), options);
        bool haveAllPassed = await rehearsal.RunAsync(async setup =>
        {
            string folder = options.Store.RunFolder(ticket.Name, setup, repeat: 1, options.BuildHost.Place);
            await ResultStore.EmptyRunAsync(folder, options.Sandbox);
            return await run.RunAsync(ticket, setup, repeat: 1);
        });
        return haveAllPassed ? ExitCode.Done : ExitCode.Stopped;
    }
}
