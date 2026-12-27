namespace Toolshed;

public class ReturnDesk(LoanRegister loans, FeeLedger fees, MemberList members)
{
    /// <summary>The member discount needs the members.</summary>
    public MemberList Members { get; } = members;

    public ReturnResult Return(string toolId, DateOnly today)
    {
        ReturnResult result = loans.Return(toolId, today);
        if (result is ReturnResult.Returned returned)
        {
            fees.Charge(returned.Loan.MemberId, LateFee.Cents(returned.Loan.Due, today));
        }

        return result;
    }
}
