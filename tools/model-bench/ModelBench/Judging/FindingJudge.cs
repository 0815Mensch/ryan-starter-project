using System.Globalization;
using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Judging;

internal sealed partial class FindingJudge(
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    JudgeOptions options)
{
    public async Task<MatchResult> RunAsync(IReadOnlyList<FindingBatch> batches, string counted)
    {
        if (batches.Count == 0)
        {
            return new Matched(Findings: 0, UnreadableReviews: 0);
        }

        using TemporaryFolder folder = TemporaryFolder.Create("judge");
        JudgeBench bench = await JudgeSession.CreateBenchAsync(resolveModelAsync, folder.Path);
        int judged = 0;
        int unreadable = 0;
        foreach (FindingBatch batch in batches)
        {
            string[] open = [.. batch.Findings.Where(finding => !batch.IsJudged(finding, bench.ModelId))];
            MatchResult step = open.Length == 0
                ? new Matched(Findings: 0, UnreadableReviews: 0)
                : await AskAsync(batch, open, bench);
            if (step is MatchStopped stopped)
            {
                return stopped with { Findings = judged };
            }

            judged += step.Findings;
            unreadable += ((Matched)step).UnreadableReviews;
        }

        await options.Output.WriteLineAsync($"{counted}: {judged.ToString(CultureInfo.InvariantCulture)}");
        return new Matched(Findings: judged, UnreadableReviews: unreadable);
    }

    private async Task<MatchResult> AskAsync(FindingBatch batch, string[] findings, JudgeBench bench)
    {
        string prompt = string.Join("\n\n", batch.WriteMaterial(), "## The findings", Number(findings));
        if (ScoredSize.IsTooLong(prompt))
        {
            return await PassOverAsync(ScoredSize.TooLongPrompt);
        }

        SessionRun run = await sessions.RunAsync(JudgeSession.CreateRequest(prompt, bench, options.SessionLimit));
        Judgement judgement = new Judgement(bench.ModelId, run.Transcript);
        return run.Outcome switch
        {
            Completed completed => await SaveAsync(batch, findings, completed.Text, judgement),
            ModelFailed { Reason: FailReason.ContextLimit } => await PassOverAsync(ScoredSize.TooLongPrompt),
            SessionOutcome outcome => await StopAsync(JudgeSession.Describe(outcome)),
        };
    }

    private async Task<MatchResult> PassOverAsync(string why)
    {
        await options.Output.WriteLineAsync($"Nothing stored, {why}.");
        return new Matched(Findings: 0, UnreadableReviews: 1);
    }

    private async Task<MatchResult> StopAsync(string reason)
    {
        await options.Output.WriteLineAsync($"Stopped: {reason}");
        return new MatchStopped(reason, Findings: 0);
    }

    private async Task<MatchResult> SaveAsync(
        FindingBatch batch,
        string[] findings,
        string reply,
        Judgement judgement)
    {
        if (!TryReadAnswer(reply, batch.Answers, findings.Length, out IReadOnlyList<GivenAnswer> answers))
        {
            return await PassOverAsync("the judge's answer does not answer every finding once");
        }

        foreach ((string finding, GivenAnswer answer) in findings.Zip(answers))
        {
            batch.Save(finding, answer, judgement);
        }

        return new Matched(Findings: findings.Length, UnreadableReviews: 0);
    }

    private static string Number(string[] findings) => string.Join(
        '\n',
        findings.Select((finding, index) =>
            $"{(index + 1).ToString(CultureInfo.InvariantCulture)}. {finding.ReplaceLineEndings("\n   ")}"));

    private static bool TryReadAnswer(
        string reply,
        IReadOnlyList<string> taken,
        int count,
        out IReadOnlyList<GivenAnswer> answers)
    {
        Match[] lines =
        [
            .. AnswerLine().Matches(reply.ReplaceLineEndings("\n"))
                .Where(line => taken.Contains(ReadWord(line), StringComparer.Ordinal)),
        ];
        answers =
        [
            .. Enumerable.Range(1, count).SelectMany(number => lines
                .Where(line => line.Groups["number"].Value == number.ToString(CultureInfo.InvariantCulture))
                .Take(1)
                .Select(line => new GivenAnswer(ReadWord(line), line.Groups["reason"].Value))),
        ];
        return lines.Length == count && answers.Count == count;
    }

    private static string ReadWord(Match line) => line.Groups["answer"].Value.ToLowerInvariant();

    [GeneratedRegex(
        @"^[ \t]*([-*+>][ \t]+)?[*_`]*(finding[ \t]+)?(?<number>[0-9]+)[*_`]*[:.)][*_` \t]*(?<answer>[a-z]+)[*_`]*"
        + @"[ \t]*[-–—:.;][*_`]*[ \t]+(?<reason>\S.*?)[ \t]*$",
        RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture)]
    private static partial Regex AnswerLine();
}

internal abstract record FindingBatch(IReadOnlyList<string> Findings)
{
    public abstract IReadOnlyList<string> Answers { get; }

    public abstract bool IsJudged(string finding, string judgeModel);

    public abstract string WriteMaterial();

    public abstract void Save(string finding, GivenAnswer answer, Judgement judgement);
}

internal sealed record GivenAnswer(string Answer, string Reason);
