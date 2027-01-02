using ModelBench.Sessions;

namespace ModelBench.Judging;

internal sealed class JudgeSessions(ISessionRunner sessions, TimeSpan sessionLimit)
{
    private const string ShortQuestion = "Answer only: ok";

    public async Task<IJudgeReply> AskAsync(string prompt, JudgeBench bench)
    {
        if (ScoredSize.IsTooLong(prompt))
        {
            return new Unanswered(ScoredSize.TooLongPrompt);
        }

        SessionRun run = await RunAsync(prompt, bench);
        return run.Outcome switch
        {
            Completed completed => new Answered(completed.Text, new Judgement(bench.ModelId, run.Transcript)),
            ModelFailed { Reason: FailReason.ContextLimit } => new Unanswered(ScoredSize.TooLongPrompt),
            SessionOutcome failure when StopsEverySession(failure) => new Gone(JudgeSession.Describe(failure)),
            SessionOutcome failure => await FindOutAfterAsync(failure, bench),
        };
    }

    private static bool StopsEverySession(SessionOutcome failure) =>
        failure is UsageLimited or ModelFailed { Reason: FailReason.DiskFull };

    // What the judge was asked may make its session fail, so only a question of the runner's own tells.
    private async Task<IJudgeReply> FindOutAfterAsync(SessionOutcome failure, JudgeBench bench)
    {
        SessionRun run = await RunAsync(ShortQuestion, bench);
        return run.Outcome is Completed
            ? new Unanswered($"the judge gave no answer ({JudgeSession.Describe(failure)})")
            : new Gone(JudgeSession.Describe(run.Outcome));
    }

    private Task<SessionRun> RunAsync(string prompt, JudgeBench bench) =>
        sessions.RunAsync(JudgeSession.CreateRequest(prompt, bench, sessionLimit));
}

internal interface IJudgeReply;

internal sealed record Answered(string Text, Judgement Judgement) : IJudgeReply;

internal sealed record Unanswered(string Why) : IJudgeReply;

internal sealed record Gone(string Reason) : IJudgeReply;
