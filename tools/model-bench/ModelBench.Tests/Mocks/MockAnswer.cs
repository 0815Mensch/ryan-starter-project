using System.Net;

namespace ModelBench.Tests.Mocks;

public abstract record MockAnswer
{
    public long InputTokens { get; init; } = 100;

    public long CachedTokens { get; init; }

    public long OutputTokens { get; init; } = 10;

    public virtual string ReadText() => "";
}

public sealed record TextAnswer(string Text) : MockAnswer
{
    public string StopReason { get; init; } = "end_turn";

    public override string ReadText() => Text;
}

public sealed record ToolAnswer(string Name, string Input) : MockAnswer
{
    // The server numbers its tool calls, since a wrapper tells them apart by this.
    public int Number { get; init; }

    public string CallId => $"call_{Number}";
}

public sealed record ErrorAnswer(HttpStatusCode Status, string Message) : MockAnswer;

public sealed record StreamErrorAnswer(string Message) : MockAnswer;

public sealed record CutOffAnswer : MockAnswer;

public sealed record SilentAnswer : MockAnswer;

public sealed record NoAnswer : MockAnswer;
