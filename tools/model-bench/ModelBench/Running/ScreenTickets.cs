namespace ModelBench.Running;

public static class ScreenTickets
{
    public static readonly IReadOnlyList<ScreenTicket> All =
    [
        new ScreenTicket(
            Name: "2-1-opening-hours",
            Likelihood: Likelihood.Occasional,
            Abilities: "Write a new class from a stated text format: one opening day per line, open from the opening "
                + "time up to but not at the closing time, closed on a day without a line, LF and CR LF read "
                + "alike, any other line refused with an error that names its number."),
        new ScreenTicket(
            Name: "3-1-tool-condition",
            Likelihood: Likelihood.Common,
            Abilities: "Carry a new field through existing code: a tool's condition is saved and read back, a file "
                + "from before the field still loads, and lending a damaged tool is refused with a new result "
                + "while a worn one is lent."),
        new ScreenTicket(
            Name: "3-3-loan-limit",
            Likelihood: Likelihood.Common,
            Abilities: "Add one rule across two classes: a member holds at most 3 tools, open loans and reservations "
                + "together, checked on borrowing and on reserving, without counting returned loans, other "
                + "members' tools or a reserved tool twice."),
        new ScreenTicket(
            Name: "4-1-reservation-queue",
            Likelihood: Likelihood.Occasional,
            Abilities: "Turn one reservation per tool into a queue with deadlines: served in order with no member "
                + "twice, 3 days to collect from a return at the desk, the following days for each next member "
                + "worked out from the date, lapsed places dropped, cancelling moves the next up, other tools "
                + "untouched.")
        {
            Caveat = "This ticket is bigger than a normal story (likely two): failing it does not show that a "
                + "model fails smaller stories.",
        },
    ];

    public static readonly IReadOnlyList<string> Names = [.. All.Select(ticket => ticket.Name)];
}

public sealed record ScreenTicket(string Name, Likelihood Likelihood, string Abilities)
{
    public string? Caveat { get; init; }
}

public enum Likelihood
{
    Common,
    Occasional,
    Rare,
}
