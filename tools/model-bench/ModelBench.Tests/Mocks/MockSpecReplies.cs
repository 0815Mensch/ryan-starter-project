namespace ModelBench.Tests.Mocks;

public sealed record MockSpecReplies
{
    public const string WrittenSpec =
        "# Late fee\n\n## Description\nThe fee.\n\n## Acceptance criteria\n- [ ] 1. It is 50.\n";

    public string Reply { get; init; } = "READY";

    public string FixReply { get; init; } = "READY";

    public string Review { get; init; } = MockReviewedRun.FindsNothing;

    public string Spec { get; init; } = WrittenSpec;
}
