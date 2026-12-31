using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench;

public static class SpecReviewCommand
{
    public const string Option = "--spec-review-test";

    public static ReviewCall Read(IReadOnlyList<string> arguments)
    {
        List<ModelChoice> reviewers = [];
        List<string> options = [];
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? name))
        {
            if (name != Option && !SharedOptions.All.Contains(name))
            {
                throw new FormatException(
                    $"{Option} takes no {name}: it reviews every spec case of every ticket with each model named.");
            }

            string value = ReviewCall.ReadValue(name, left);
            if (name == Option)
            {
                reviewers.AddRange(value.Split(',').Select(ModelChoice.Parse));
            }
            else
            {
                options.AddRange([name, value]);
            }
        }

        return new ReviewCall([.. reviewers.Distinct()], options);
    }
}

public sealed partial class CommandLine
{
    private static bool IsReviewTestCall(IReadOnlyList<string> arguments) =>
        arguments.Contains(ReviewCall.Option) || arguments.Contains(SpecReviewCommand.Option);

    private Task<ExitCode> RunEitherReviewTestAsync(IReadOnlyList<string> arguments, RepositoryFiles files) =>
        arguments.Contains(ReviewCall.Option)
            ? RunReviewTestAsync(ReviewCall.Read(arguments), files)
            : RunSpecReviewTestAsync(SpecReviewCommand.Read(arguments), files);

    private async Task<ExitCode> RunSpecReviewTestAsync(ReviewCall call, RepositoryFiles files)
    {
        RunCommand command = ParseArguments(call.Options, files);
        call.ThrowIfNotPossibleIn(command.Builds);
        RunOptions options = CreateOptions(command, files);
        List<Ticket> tickets = [.. Ticket.ReadAll(files.BenchFolder).Where(SpecReviewCases.HasPlanted)];
        if (tickets.Count == 0)
        {
            await output.WriteLineAsync("No ticket has spec cases, so no spec is reviewed.");
            return ExitCode.Done;
        }

        Ticket.ThrowIfSpecMissing(tickets);
        using LocalModels models = new LocalModels(ModelServer);
        await ThrowIfContextTooSmallAsync(call.Reviewers, models);
        IEnumerable<SkillSet> trialSkills = StartCheckRequest.ListSpecReviewTrialSkills(call.Reviewers);
        await ThrowIfStartFailsAsync(command, files, options, trialSkills);
        ReviewBench bench = new ReviewBench(
            Files: files,
            Sessions: CreateRunner(call.Reviewers.Any(model => model.IsLocal), models, files),
            LoadModelAsync: model => models.LoadAsync(model, resolveModelAsync),
            Options: options,
            ResultsFolder: command.ResultsFolder,
            Time: Time,
            Output: output);
        ReviewTestResult result = await new SpecReviewTest(bench).RunAsync(call.Reviewers);
        return result is ReviewTestResult.Done ? ExitCode.Done : ExitCode.Stopped;
    }
}
