namespace Toolshed;

public record Loan(string ToolId, string MemberId, DateOnly Borrowed, DateOnly Due, ReturnState State);

public abstract record ReturnState
{
    public sealed record Open : ReturnState;

    public sealed record ReturnedOn(DateOnly Day) : ReturnState;
}
