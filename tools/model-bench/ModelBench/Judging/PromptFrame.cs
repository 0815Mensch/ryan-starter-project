namespace ModelBench.Judging;

public static class PromptFrame
{
    public const string Rubric = "{rubric}";

    public const string Ticket = "{ticket}";

    public const string Spec = "{spec}";

    public const string Marker = "{marker}";

    public const string Scored = "{scored}";

    public const string Path = "{path}";

    public static ScoringGroup<IScoredText> GroupOf(string scoredText) =>
        new ScoringGroup<IScoredText>([new ScoredPlaceholder(scoredText)]);

    private sealed record ScoredPlaceholder(string Text) : IScoredText;
}
