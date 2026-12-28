namespace Toolshed;

public abstract record BorrowResult
{
    public sealed record Borrowed(Loan Loan) : BorrowResult;

    public sealed record ToolUnknown : BorrowResult;

    public sealed record MemberUnknown : BorrowResult;

    public sealed record ToolOnLoan : BorrowResult;

    public sealed record ToolReserved : BorrowResult;
}
