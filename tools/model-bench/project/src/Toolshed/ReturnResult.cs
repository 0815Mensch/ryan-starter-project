namespace Toolshed;

public abstract record ReturnResult
{
    public sealed record Returned(Loan Loan) : ReturnResult;

    public sealed record NotOnLoan : ReturnResult;
}
