using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ModelBench.Sessions;

public static partial class ReplyLine
{
    public static Reply Read(string finalText)
    {
        string lastLine = finalText.TrimEnd().Split('\n')[^1];
        Match match = ReplyPattern().Match(lastLine);
        return match switch
        {
            { Success: false } => new Unreadable(),
            _ when match.Groups["blocked"].Success => new Blocked(match.Groups["what"].Value),
            _ => new Ready(),
        };
    }

    public static Reply ReadFrom(SessionOutcome outcome) =>
        outcome is Completed { Text: string finalText } ? Read(finalText) : new Unreadable();

    [GeneratedRegex(
        @"\A[\s*_`]*(READY[\s*_`.]*|(?<blocked>BLOCKED)([\s*_`]*:)?[\s*_`]*(?<what>|(?<=[\s:*_`]).*?)[\s*_`]*)\z",
        RegexOptions.ExplicitCapture)]
    private static partial Regex ReplyPattern();
}

[JsonDerivedType(typeof(Ready), nameof(Ready))]
[JsonDerivedType(typeof(Blocked), nameof(Blocked))]
[JsonDerivedType(typeof(Unreadable), nameof(Unreadable))]
public abstract record Reply;

public sealed record Ready() : Reply;

public sealed record Blocked(string What) : Reply;

public sealed record Unreadable() : Reply;
