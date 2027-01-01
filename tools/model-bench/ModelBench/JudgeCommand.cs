using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;

namespace ModelBench;

public sealed class JudgeCommand(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    TextWriter output)
{
    public async Task<ExitCode> RunAsync(RunCommand command) => ExitCodeOf(await ScoreAsync(command));

    public async Task<JudgeResult> ScoreAsync(RunCommand command)
    {
        JudgeOptions options = new JudgeOptions(
            command.ResultsFolder,
            TimeSpan.FromMinutes(command.Limits.SessionMinutes),
            Random.Shared,
            output);
        JudgeResult result = await new Judge(files, sessions, resolveModelAsync, options).RunAsync();
        await output.WriteLineAsync($"Scores of changes stored: {result.Scored}");
        return await new SpecJudge(files, sessions, resolveModelAsync, options).RunAfterAsync(result);
    }

    public static ExitCode ExitCodeOf(JudgeResult result) =>
        result is Judged { UnreadableGroups: 0 } ? ExitCode.Done : ExitCode.Stopped;
}

public sealed class JudgeRun(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    TextWriter output)
{
    public async Task<ExitCode> RunAsync(RunCommand command)
    {
        JudgeResult scoring = await new JudgeCommand(files, sessions, resolveModelAsync, output).ScoreAsync(command);
        if (scoring is JudgeStopped)
        {
            return ExitCode.Stopped;
        }

        ExitCode scored = JudgeCommand.ExitCodeOf(scoring);
        TimeSpan sessionLimit = TimeSpan.FromMinutes(command.Limits.SessionMinutes);
        JudgeOptions options = new JudgeOptions(command.ResultsFolder, sessionLimit, Random.Shared, output);
        MatchResult matched = await new FindingMatches(files, sessions, resolveModelAsync, options).RunAsync();
        if (matched is MatchStopped)
        {
            return ExitCode.Stopped;
        }

        MatchResult validated =
            await new CleanFindingChecks(files, sessions, resolveModelAsync, options).RunAsync();
        bool isEveryAnswerRead =
            matched is Matched { UnreadableReviews: 0 } && validated is Matched { UnreadableReviews: 0 };
        return isEveryAnswerRead ? scored : ExitCode.Stopped;
    }
}
