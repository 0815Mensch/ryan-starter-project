namespace Toolshed;

public class OverdueList(TimeProvider clock)
{
    public IReadOnlyList<Loan> Of(IEnumerable<Loan> loans)
    {
        DateOnly today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        return [.. loans.Where(loan => loan.State is ReturnState.Open && loan.Due < today)];
    }
}
