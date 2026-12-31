using ModelBench.Judging;

namespace ModelBench.Tests;

public sealed class TicketNotesTests
{
    [Fact]
    public void Assert_the_block_is_that_of_criterion_48()
    {
        const string expected =
            "## What the tickets test\n\n"
            + "- `2-1-opening-hours` (occasional request): Write a new class from a stated text format: one "
                + "opening day per line, open from the opening time up to but not at the closing time, closed on a "
                + "day without a line, LF and CR LF read alike, any other line refused with an error that names its "
                + "number.\n"
            + "- `3-1-tool-condition` (common request): Carry a new field through existing code: a tool's "
                + "condition is saved and read back, a file from before the field still loads, and lending a "
                + "damaged tool is refused with a new result while a worn one is lent.\n"
            + "- `3-3-loan-limit` (common request): Add one rule across two classes: a member holds at most 3 "
                + "tools, open loans and reservations together, checked on borrowing and on reserving, without "
                + "counting returned loans, other members' tools or a reserved tool twice.\n"
            + "- `4-1-reservation-queue` (occasional request): Turn one reservation per tool into a queue with "
                + "deadlines: served in order with no member twice, 3 days to collect from a return at the desk, "
                + "the following days for each next member worked out from the date, lapsed places dropped, "
                + "cancelling moves the next up, other tools untouched. This ticket is bigger than a normal story "
                + "(likely two): failing it does not show that a model fails smaller stories.";

        Assert.Equal(expected, TicketNotes.List());
    }
}
