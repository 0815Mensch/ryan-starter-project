namespace Toolshed;

public class ReturnDesk(LoanRegister loans, FeeLedger fees)
{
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
