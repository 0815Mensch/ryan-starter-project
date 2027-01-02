using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Judging;

internal sealed class JudgeCalls(ISessionRunner sessions, JudgeOptions options)
{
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
            SessionRun run = await sessions.RunAsync(
                JudgeSession.CreateRequest(call.Prompt, bench, options.SessionLimit));
            SessionOutcome outcome = run.Outcome;
            if (outcome is not Completed completed)
            {
                string reason = JudgeSession.Describe(outcome);
                await options.Output.WriteLineAsync($"Stopped: {reason}");
                return new JudgeStopped(reason, scored);
            }

            Judgement judgement = new Judgement(bench.ModelId, run.Transcript);
            if (call.TrySave(completed.Text, judgement, out int saved))
            {
                scored += saved;
                await options.Output.WriteLineAsync($"Scores stored of {call.Ticket}: {saved}");
            }
            else
            {
                unreadable++;
                await options.Output.WriteLineAsync(
                    $"Nothing stored, the judge's answer does not score every letter once as asked: {call.Ticket}");
            }
        }

        return new Judged(Scored: scored, UnreadableGroups: unreadable);
    }
}

internal delegate bool TrySaveAnswer(string answer, Judgement judgement, out int saved);

internal sealed record JudgeCall(string Ticket, string Prompt, TrySaveAnswer TrySave)
{
    public static JudgeCall Of<T>(
        string ticket,
        string prompt,
        ScoringGroup<T> group,
        Regex scoreLine,
        Func<IReadOnlyList<GivenPoints<T>>, Judgement, int> save)
        where T : IScoredText =>
        new JudgeCall(ticket, prompt, (string answer, Judgement judgement, out int saved) =>
        {
            bool isRead = group.TryReadAnswer(answer, scoreLine, out IReadOnlyList<GivenPoints<T>> given);
            saved = isRead ? save(given, judgement) : 0;
            return isRead;
        });
}

internal sealed record Judgement(string ModelId, Transcript Session);
