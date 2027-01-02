using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Judging;

internal sealed class JudgeCalls(ISessionRunner sessions, JudgeOptions options)
{
    private readonly JudgeSessions _judge = new JudgeSessions(sessions, options.SessionLimit);

    public async Task<JudgeResult> AskAsync(
        Func<ModelChoice, Task<string>> resolveModelAsync,
        Func<JudgeBench, IEnumerable<JudgeCall>> planCalls)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("judge");
        JudgeBench bench = await JudgeSession.CreateBenchAsync(resolveModelAsync, folder.Path);
        return await AskAsync(planCalls(bench), bench);
    }

    private async Task<JudgeResult> AskAsync(IEnumerable<JudgeCall> calls, JudgeBench bench)
    {
        int scored = 0;
        int unreadable = 0;
        foreach (JudgeCall call in calls)
        {
            ICallEnd end = await AskAsync(call, bench);
            if (end is Halted halted)
            {
                await options.Output.WriteLineAsync($"Stopped: {halted.Reason}");
                return new JudgeStopped(halted.Reason, scored);
            }

            if (end is Saved saved)
            {
                scored += saved.Count;
                await options.Output.WriteLineAsync($"Scores stored of {call.Ticket}: {saved.Count}");
            }
            else if (end is Unscored unscored)
            {
                unreadable++;
                await options.Output.WriteLineAsync($"Nothing stored, {unscored.Why}: {call.Ticket}");
            }
        }

        return new Judged(Scored: scored, UnreadableGroups: unreadable);
    }

    private async Task<ICallEnd> AskAsync(JudgeCall call, JudgeBench bench) => call switch
    {
        GroupCall group => Save(group, await _judge.AskAsync(group.Prompt, bench)),
        ImpossibleCall impossible => new Unscored(impossible.Why),
        _ => throw new UnreachableException(),
    };

    private static ICallEnd Save(GroupCall group, IJudgeReply reply) => reply switch
    {
        Answered answered when group.TrySave(answered.Text, answered.Judgement, out int saved) => new Saved(saved),
        Answered => new Unscored("the judge's answer does not score every letter once as asked"),
        Unanswered unanswered => new Unscored(unanswered.Why),
        Gone gone => new Halted(gone.Reason),
        _ => throw new UnreachableException(),
    };

    private interface ICallEnd;

    private sealed record Saved(int Count) : ICallEnd;

    private sealed record Unscored(string Why) : ICallEnd;

    private sealed record Halted(string Reason) : ICallEnd;
}

internal delegate bool TrySaveAnswer(string answer, Judgement judgement, out int saved);

internal abstract record JudgeCall(string Ticket);

internal sealed record ImpossibleCall(string Ticket, string Why) : JudgeCall(Ticket);

internal sealed record GroupCall(string Ticket, string Prompt, TrySaveAnswer TrySave) : JudgeCall(Ticket)
{
    public static GroupCall Of<T>(
        string ticket,
        string prompt,
        ScoringGroup<T> group,
        Func<IReadOnlyList<GivenPoints<T>>, Judgement, int> save)
        where T : IScoredText =>
        new GroupCall(ticket, prompt, (string answer, Judgement judgement, out int saved) =>
        {
            bool isRead = group.TryReadAnswer(answer, out IReadOnlyList<GivenPoints<T>> given);
            saved = isRead ? save(given, judgement) : 0;
            return isRead;
        });
}

internal sealed record Judgement(string ModelId, Transcript Session);
