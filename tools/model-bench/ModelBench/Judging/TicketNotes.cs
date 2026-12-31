using ModelBench.Running;

namespace ModelBench.Judging;

public static class TicketNotes
{
    private const string Heading = "## What the tickets test";

    public static string List() =>
        $"{Heading}\n\n{string.Join('\n', ScreenTickets.All.Select(Describe))}";

    private static string Describe(ScreenTicket ticket)
    {
        string likelihood = ticket.Likelihood.ToString().ToLowerInvariant();
        string line = $"- `{ticket.Name}` ({likelihood} request): {ticket.Abilities}";
        return ticket.Caveat is null ? line : $"{line} {ticket.Caveat}";
    }
}
