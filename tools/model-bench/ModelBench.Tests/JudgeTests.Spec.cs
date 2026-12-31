using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class JudgeTests
{
    [Fact]
    public async Task Assert_the_judge_gets_the_spec_after_the_ticket()
    {
        _scoring.AddRun(Rough);

        await _scoring.JudgeAsync();

        string prompt = Assert.Single(_scoring.Sessions.Requests).Prompt;
        string[] parts = [MockRepository.TicketTitle, MockRepository.SpecText, "## Change A"];
        int[] places = [.. parts.Select(part => prompt.IndexOf(part, StringComparison.Ordinal))];
        Assert.DoesNotContain(-1, places);
        Assert.Equal(places.Order(), places);
    }

    [Fact]
    public async Task Assert_a_changed_spec_scores_a_change_again()
    {
        _scoring.AddRun(Rough);
        await _scoring.JudgeAsync();
        await File.AppendAllTextAsync(
            _scoring.Ticket.SpecFile,
            "One more criterion.\n",
            TestContext.Current.CancellationToken);
        _scoring.AddRun(Rough);
        // With the ticket hash brought up to date, only the spec hash tells these scores apart.
        ScoreStore store = new ScoreStore(_scoring.ResultsFolder);
        string ticketHash = RunKey.HashTicket(_scoring.Files, _scoring.Ticket);
        foreach (Score score in _scoring.ReadScores())
        {
            store.Save(score with { TicketHash = ticketHash });
        }

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Equal(new Judged(Scored: 2, UnreadableGroups: 0), result);
        Assert.Contains("One more criterion.", _scoring.Sessions.Requests[^1].Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_ticket_without_a_spec_is_not_scored_and_said()
    {
        File.Delete(_scoring.Ticket.SpecFile);
        _scoring.AddRun(Rough);

        await _scoring.JudgeAsync();

        Assert.Empty(_scoring.Sessions.Requests);
        Assert.Contains("no approved spec", _scoring.Output.ToString(), StringComparison.Ordinal);
    }
}
