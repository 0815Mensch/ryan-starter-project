namespace ModelBench.Judging;

public static class TicketSizeNote
{
    private const string ReservationQueue = "4-1-reservation-queue";

    private const string Sentence =
        $"Ticket {ReservationQueue} is bigger than a normal story (likely two). "
        + "Failing it does not show that a model fails smaller stories.";

    public static IEnumerable<string> For(IEnumerable<string> tickets) =>
        tickets.Contains(ReservationQueue) ? [Sentence] : [];
}
