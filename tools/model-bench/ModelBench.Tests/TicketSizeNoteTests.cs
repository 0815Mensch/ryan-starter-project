using ModelBench.Judging;
using ModelBench.Running;

namespace ModelBench.Tests;

public sealed class TicketSizeNoteTests
{
    private const string ReservationQueue = "4-1-reservation-queue";

    [Fact]
    public void Assert_a_list_with_the_reservation_queue_ticket_gets_the_size_note()
    {
        string note = Assert.Single(TicketSizeNote.For(ScreenTickets.Names));

        Assert.Contains("bigger than a normal story (likely two)", note, StringComparison.Ordinal);
        Assert.Contains("Failing it does not show that a model fails smaller stories", note, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_list_without_the_reservation_queue_ticket_gets_no_size_note()
    {
        string[] others = [.. ScreenTickets.Names.Where(ticket => ticket != ReservationQueue)];

        Assert.Empty(TicketSizeNote.For(others));
    }
}
