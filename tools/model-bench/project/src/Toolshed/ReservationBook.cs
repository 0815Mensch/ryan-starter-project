using System.Diagnostics.CodeAnalysis;

namespace Toolshed;

public class ReservationBook(ToolCatalogue catalogue, MemberList members, Func<string, int> countOpenLoans)
{
    /// <summary>The loan limit needs the count of open loans.</summary>
    public Func<string, int> CountOpenLoans { get; } = countOpenLoans;

    private readonly OrderedDictionary<string, Reservation> _reservations = [];

    public IReadOnlyList<Reservation> All => [.. _reservations.Values];

    public ReserveResult Reserve(string toolId, string memberId, DateOnly today)
    {
        if (!catalogue.TryFind(toolId, out _))
        {
            return new ReserveResult.ToolUnknown();
        }

        if (!members.TryFind(memberId, out _))
        {
            return new ReserveResult.MemberUnknown();
        }

        if (_reservations.ContainsKey(toolId))
        {
            return new ReserveResult.AlreadyReserved();
        }

        _reservations.Add(toolId, new Reservation(ToolId: toolId, MemberId: memberId, Made: today));
        return new ReserveResult.Reserved();
    }

    public bool TryGetHolder(string toolId, [MaybeNullWhen(false)] out string memberId)
    {
        bool isReserved = _reservations.TryGetValue(toolId, out Reservation? reservation);
        memberId = reservation?.MemberId;
        return isReserved;
    }

    public void Cancel(string toolId) => _reservations.Remove(toolId);
}

public record Reservation(string ToolId, string MemberId, DateOnly Made);
