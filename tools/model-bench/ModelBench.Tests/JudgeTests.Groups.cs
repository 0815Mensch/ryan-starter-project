using System.Text.RegularExpressions;
using ModelBench.Judging;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class JudgeTests
{
    private const int HalfOfWhatItTakesInThePrompt = 60_000;

    [Fact]
    public async Task Assert_groups_have_at_most_4_and_always_the_reference()
    {
        foreach (int number in Enumerable.Range(1, 7))
        {
            _scoring.AddRun(MockScoring.CreateDiffWorth(3, $"change {number}"));
        }

        JudgeResult result = await _scoring.JudgeAsync();

        int[] sizes = [.. _scoring.Sessions.Requests.Select(call => MockJudgeSessions.ReadLetters(call.Prompt).Count)];
        Assert.Equal([4, 4, 2, 4, 4, 2, 4, 4, 2], sizes);
        Assert.All(_scoring.Sessions.Requests, call => Assert.Contains(
            MockScoring.ReferenceLine,
            call.Prompt,
            StringComparison.Ordinal));
        Assert.Equal(new Judged(Scored: 30, UnreadableGroups: 0), result);
        Assert.Equal(30, _scoring.ReadScores().Count);
    }

    [Fact]
    public async Task Assert_large_changes_share_a_group_only_up_to_the_size_limit()
    {
        foreach (int number in Enumerable.Range(1, 3))
        {
            string name = $"change {number} {new string('a', HalfOfWhatItTakesInThePrompt)}";
            _scoring.AddRun(MockScoring.CreateDiffWorth(3, name));
        }

        string largest = MockScoring.CreateDiffWorth(4, new string('a', 300_000));
        _scoring.AddRun(largest);

        JudgeResult result = await _scoring.JudgeAsync();

        int[] sizes = [.. _scoring.Sessions.Requests.Select(call => MockJudgeSessions.ReadLetters(call.Prompt).Count)];
        Assert.DoesNotContain(4, sizes);
        Assert.Contains(3, sizes);
        Assert.All(
            _scoring.Sessions.Requests.Where(call => call.Prompt.Length > 600_000),
            call => Assert.Equal(2, MockJudgeSessions.ReadLetters(call.Prompt).Count));
        Assert.Equal(0, Assert.IsType<Judged>(result).UnreadableGroups);
        Assert.Equal([4, 4, 4], _scoring.ReadPoints(largest));
    }

    [Fact]
    public async Task Assert_a_prompt_the_judge_refuses_as_too_long_stops_no_other_change()
    {
        string largest = MockScoring.CreateDiffWorth(4, new string('a', 300_000));
        _scoring.AddRun(largest);
        _scoring.AddRun(Rough);
        _scoring.Sessions.Answer = prompt => prompt.Length > 600_000
            ? MockJudgeSessions.RefuseAsTooLong()
            : MockJudgeSessions.Reply(_scoring.Sessions.ScoreByMark(prompt));

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Equal(new Judged(Scored: 6, UnreadableGroups: 3), result);
        Assert.Equal([2, 2, 2], _scoring.ReadPoints(Rough));
        Assert.Empty(_scoring.ReadPoints(largest));
        Assert.Contains(
            $"Nothing stored, the prompt is too long for the judge: {MockRepository.TicketName}",
            _scoring.Output.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_prompt_no_model_can_read_is_not_sent()
    {
        const int justFits = 2_096_800;
        _scoring.AddRun(MockScoring.CreateDiffWorth(4, new string('a', justFits)));

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Equal(new Judged(Scored: 0, UnreadableGroups: 3), result);
        Assert.Empty(_scoring.Sessions.Requests);
    }

    [Theory]
    [InlineData(2_200_000)]
    [InlineData(5_000_000)]
    public async Task Assert_a_change_no_model_can_read_is_put_into_no_group(int length)
    {
        _scoring.AddRun(MockScoring.CreateDiffWorth(4, new string('a', length)));
        _scoring.AddRun(Rough);

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Equal(new Judged(Scored: 6, UnreadableGroups: 1), result);
        Assert.Equal(3, _scoring.Sessions.Requests.Count);
        Assert.Contains(
            $"A change of {MockRepository.TicketName} is too long for the judge.",
            _scoring.Output.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_each_of_3_rounds_holds_every_change_once_in_groups_dealt_anew()
    {
        foreach (int number in Enumerable.Range(1, 7))
        {
            _scoring.AddRun(MockScoring.CreateDiffWorth(3, $"change {number}"));
        }

        await _scoring.JudgeAsync();

        string[][] groups =
        [
            .. _scoring.Sessions.Requests.Select(call => (string[])
            [
                .. Regex.Matches(call.Prompt, @"^\+// (change \d)", RegexOptions.Multiline)
                    .Select(match => match.Groups[1].Value)
                    .Order(StringComparer.Ordinal),
            ]),
        ];
        string[][][] rounds = [.. groups.Chunk(3)];
        Assert.All(rounds, round => Assert.Equal(
            Enumerable.Range(1, 7).Select(number => $"change {number}"),
            round.SelectMany(group => group).Order(StringComparer.Ordinal)));
        Assert.True(rounds
            .Select(round => string.Join(';', round.Select(group => string.Join(',', group))
                .Order(StringComparer.Ordinal)))
            .Distinct()
            .Count() > 1);
    }

    [Fact]
    public async Task Assert_every_score_of_the_reference_is_stored()
    {
        string reference = await File.ReadAllTextAsync(
            _scoring.Ticket.ReferenceDiff,
            TestContext.Current.CancellationToken);
        _scoring.AddRun(Rough);
        await _scoring.JudgeAsync();
        _scoring.AddRun(Plain);
        _scoring.Sessions.ReferencePoints = 1;

        await _scoring.JudgeAsync();

        Assert.Equal([2, 2, 2], _scoring.ReadPoints(Rough));
        Assert.Equal([3, 3, 3], _scoring.ReadPoints(Plain));
        Assert.Equal([1, 1, 1, 5, 5, 5], _scoring.ReadPoints(reference).Order());
    }

    [Fact]
    public async Task Assert_a_stopped_call_goes_on_without_scoring_again()
    {
        foreach (int number in Enumerable.Range(1, 4))
        {
            _scoring.AddRun(MockScoring.CreateDiffWorth(3, $"change {number}"));
        }

        _scoring.StopAfterSessions(3);
        await _scoring.JudgeAsync();
        _scoring.Sessions.Answer = prompt => MockJudgeSessions.Reply(_scoring.Sessions.ScoreByMark(prompt));
        int before = _scoring.Sessions.Requests.Count;

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Equal(before + 3, _scoring.Sessions.Requests.Count);
        Assert.Equal(new Judged(Scored: 8, UnreadableGroups: 0), result);
        Assert.All(
            Enumerable.Range(1, 4),
            number => Assert.Equal(3, _scoring.ReadPoints(MockScoring.CreateDiffWorth(3, $"change {number}")).Length));
    }

    [Fact]
    public async Task Assert_a_single_score_stored_before_counts_as_one_of_the_3()
    {
        _scoring.AddRun(Rough);
        await _scoring.JudgeAsync();
        _scoring.KeepOneScoreEach();

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Equal(5, _scoring.Sessions.Requests.Count);
        Assert.Equal(new Judged(Scored: 4, UnreadableGroups: 0), result);
        Assert.Equal([2, 2, 2], _scoring.ReadPoints(Rough));
        Assert.Equal(6, _scoring.ReadScores().Count);
    }
}
