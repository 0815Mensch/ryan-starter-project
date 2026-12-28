namespace Toolshed;

public class LoanRegister(ToolCatalogue catalogue, MemberList members, ReservationBook reservations)
{
    public const int LoanDays = 14;

    private readonly List<Loan> _loans = [];

    public IReadOnlyList<Loan> Loans => [.. _loans];

    public BorrowResult Borrow(string toolId, string memberId, DateOnly today)
    {
        if (!catalogue.TryFind(toolId, out _))
        {
            return new BorrowResult.ToolUnknown();
        }

        if (!members.TryFind(memberId, out _))
        {
            return new BorrowResult.MemberUnknown();
        }

        if (!IsAvailable(toolId))
        {
            return new BorrowResult.ToolOnLoan();
        }

        if (reservations.TryGetHolder(toolId, out string? holder) && holder != memberId)
        {
            return new BorrowResult.ToolReserved();
        }

        Loan loan = new Loan(
            ToolId: toolId,
            MemberId: memberId,
            Borrowed: today,
            Due: today.AddDays(LoanDays),
            State: new ReturnState.Open());
        _loans.Add(loan);
        reservations.Cancel(toolId);
        return new BorrowResult.Borrowed(loan);
    }

    public ReturnResult Return(string toolId, DateOnly today)
    {
        int index = _loans.FindIndex(loan => IsOpenLoanOf(loan, toolId));
        if (index < 0)
        {
            return new ReturnResult.NotOnLoan();
        }

        Loan returned = _loans[index] with { State = new ReturnState.ReturnedOn(today) };
        _loans[index] = returned;
        return new ReturnResult.Returned(returned);
    }

    public bool IsAvailable(string toolId) => !_loans.Exists(loan => IsOpenLoanOf(loan, toolId));

    public void Restore(Loan loan) => _loans.Add(loan);

    private static bool IsOpenLoanOf(Loan loan, string toolId) =>
        loan.ToolId == toolId && loan.State is ReturnState.Open;
}
