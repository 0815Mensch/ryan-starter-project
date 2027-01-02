using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench;

public sealed partial class CommandLine
{
    private async Task<ExitCode> RunReviewTestAsync(ReviewTestKind kind, ReviewCall call, RepositoryFiles files)
    {
        RunCommand command = ParseArguments(call.Options, files);
        ThrowIfRepeatsWithoutTicket(command);
        call.ThrowIfNotPossibleIn(command.Builds);
        RunOptions options = CreateOptions(command, files);
        Ticket[] tickets = SelectReviewTickets(kind, command, files);
        if (tickets.Length == 0 && kind.NoneToReview.Length > 0)
        {
            await _output.WriteLineAsync(kind.NoneToReview);
            return ExitCode.Done;
        }

        Ticket.ThrowIfSpecMissing(tickets);
        using LocalModels models = new LocalModels(ModelServer);
        await ThrowIfContextTooSmallAsync(call.Reviewers, models);
        IEnumerable<SkillSet> trialSkills = kind.ListTrialSkills(call.Reviewers);
        await ThrowIfStartFailsAsync(command, files, options, trialSkills);
        ReviewBench bench = new ReviewBench(
            Files: files,
            Sessions: CreateRunner(call.Reviewers.Any(model => model.IsLocal), models, files),
            LoadModelAsync: model => models.LoadAsync(model, resolveModelAsync),
            Options: options,
            ResultsFolder: command.ResultsFolder,
            Time: Time,
            Output: _output)
        {
            NamedTickets = command.TicketNames.Count > 0 ? tickets : [],
            Repeats = command.Repeats,
        };
        ReviewTestResult result = await kind.RunAsync(bench, call.Reviewers);
        return result is ReviewTestResult.Done ? ExitCode.Done : ExitCode.Stopped;
    }

    private static void ThrowIfRepeatsWithoutTicket(RunCommand command)
    {
        if (HasRepeatsWithoutTicket(command))
        {
            throw new FormatException(
                $"--repeats needs --ticket: every ticket's cases are reviewed {UsualRepeats} times.");
        }
    }

    private static Ticket[] SelectReviewTickets(ReviewTestKind kind, RunCommand command, RepositoryFiles files)
    {
        if (command.TicketNames.Count == 0)
        {
            return [.. Ticket.ReadAll(files.BenchFolder).Where(kind.HasCases)];
        }

        Ticket[] named = [.. Ticket.Find(command.TicketNames, files.BenchFolder).Distinct()];
        string[] caseless = [.. named.Where(ticket => !kind.HasCases(ticket)).Select(ticket => ticket.Name)];
        return caseless.Length == 0
            ? named
            : throw new FormatException(
                $"--ticket names a ticket with no case of this test: {string.Join(", ", caseless)}");
    }
}
