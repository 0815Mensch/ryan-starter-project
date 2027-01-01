namespace ModelBench.Judging;

public static class PromptFrame
{
    public const string Rubric = "{rubric}";

    public const string Ticket = "{ticket}";

    public const string Spec = "{spec}";

    public const string Marker = "{marker}";

    public const string Scored = "{scored}";

    public static ScoringGroup<IScoredText> Group { get; } =
        new ScoringGroup<IScoredText>([new ScoredPlaceholder()]);

    private sealed record ScoredPlaceholder : IScoredText
    {
        public string Text => Scored;
    }
}
