namespace ModelBench.Local;

internal sealed record ModelAnswer(long Input, long Output, long CacheRead, bool IsTooLong, bool HasError)
{
    public bool IsWhole { get; init; }

    public bool IsCrash { get; init; }

    public bool IsPromptRefused { get; init; }

    public string Text { get; init; } = "";

    public long PromptTokens => Input + CacheRead;

    public ModelAnswer EndedAs(AnswerEnd end) => this with
    {
        IsWhole = end == AnswerEnd.Whole,
        HasError = HasError || end is AnswerEnd.AboveLimit or AnswerEnd.BrokenOffByServer,
        IsCrash = IsCrash || end == AnswerEnd.BrokenOffByServer,
    };
}

internal enum AnswerEnd
{
    LeftByReader,
    Whole,
    AboveLimit,
    BrokenOffByServer,
}
