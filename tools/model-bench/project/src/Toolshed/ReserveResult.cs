namespace Toolshed;

public abstract record ReserveResult
{
    public sealed record Reserved : ReserveResult;

    public sealed record ToolUnknown : ReserveResult;

    public sealed record MemberUnknown : ReserveResult;

    public sealed record AlreadyReserved : ReserveResult;
}
