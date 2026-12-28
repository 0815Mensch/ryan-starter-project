namespace Toolshed;

public class FeeLedger
{
    private readonly Dictionary<string, int> _balanceCentsByMemberId = [];

    public void Charge(string memberId, int cents) =>
        _balanceCentsByMemberId[memberId] = BalanceCents(memberId) + cents;

    public int BalanceCents(string memberId) => _balanceCentsByMemberId.GetValueOrDefault(memberId);
}
