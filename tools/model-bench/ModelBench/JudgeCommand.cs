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
        await output.WriteLineAsync($"Changes scored: {result.Scored}");
        return await new SpecJudge(files, sessions, resolveModelAsync, options).RunAfterAsync(result);
    }

    public static ExitCode ExitCodeOf(JudgeResult result) =>
        result is Judged { UnreadableGroups: 0 } ? ExitCode.Done : ExitCode.Stopped;
}
