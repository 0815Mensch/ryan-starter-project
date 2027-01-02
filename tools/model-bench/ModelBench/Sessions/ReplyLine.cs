using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ModelBench.Sessions;

public static partial class ReplyLine
{
    private static readonly Dictionary<string, ReviewKind> Kinds =
        Enum.GetValues<ReviewKind>().ToDictionary(NameOf, StringComparer.Ordinal);

    private static readonly char[] Separators = ['/', '\\'];

    public static Reply Read(string finalText)
    {
        string lastLine = TrimMarks(finalText.TrimEnd().Split('\n')[^1]);
        Match review = ReviewPattern().Match(lastLine);
        if (review.Success)
        {
            return ReadReview(review);
        }

        Match match = ReplyPattern().Match(lastLine);
        return match switch
        {
            { Success: false } => new Unreadable(),
            _ when match.Groups["blocked"].Success => new Blocked(match.Groups["what"].Value),
            _ => new Ready(),
        };
    }

    public static string NameOf(ReviewKind kind) => kind.ToString().ToLowerInvariant();

    public static Reply ReadFrom(SessionOutcome outcome, ReviewMethod method)
    {
        Reply reply = outcome is Completed { Text: string finalText } ? Read(finalText) : new Unreadable();
        return reply is ReviewAsked && method != ReviewMethod.Handoff ? new Unreadable() : reply;
    }

    private static string TrimMarks(string line) =>
        string.Concat(line.SkipWhile(IsMark).Reverse().SkipWhile(IsMark).Reverse());

    private static bool IsMark(char character) => char.IsWhiteSpace(character) || character is '*' or '_' or '`';

    private static Reply ReadReview(Match match)
    {
        string spec = match.Groups["spec"].Value;
        string range = match.Groups["range"].Value;
        if (!Kinds.TryGetValue(match.Groups["kind"].Value, out ReviewKind kind))
        {
            return new Unreadable();
        }

        string[] paths = kind == ReviewKind.Plan ? [spec, range] : [spec];
        return Array.TrueForAll(paths, IsInsideTheCopy)
            ? new ReviewAsked(kind, Spec: spec, Range: range)
            : new Unreadable();
    }

    private static bool IsInsideTheCopy(string path) =>
        path[0] is not ('/' or '\\' or '~')
        && !path.Contains(':', StringComparison.Ordinal)
        && !path.Split(Separators).Contains("..");

    // Each pattern has one way to match, as a model writes the line: it may be very long.
    [GeneratedRegex(
        @"\AREVIEW([\s*_`]*:)?[\s*_`]+(?<kind>[a-z]+)[\s`]*;[\s`]*(?<spec>[^\s;`]+)[\s`]*;"
        + @"[\s`]*(?<range>[^\s;`]+)\z",
        RegexOptions.ExplicitCapture)]
    private static partial Regex ReviewPattern();

    [GeneratedRegex(
        @"\A(READY[\s*_`.]*|(?<blocked>BLOCKED)([\s*_`]*:)?[\s*_`]*(?<what>|(?<=[\s:*_`]).*))\z",
        RegexOptions.ExplicitCapture)]
    private static partial Regex ReplyPattern();
}

[JsonDerivedType(typeof(Ready), nameof(Ready))]
[JsonDerivedType(typeof(Blocked), nameof(Blocked))]
[JsonDerivedType(typeof(ReviewAsked), nameof(ReviewAsked))]
[JsonDerivedType(typeof(Unreadable), nameof(Unreadable))]
public abstract record Reply;

public sealed record Ready() : Reply;

public sealed record Blocked(string What) : Reply;

public sealed record ReviewAsked(ReviewKind Kind, string Spec, string Range) : Reply;

public sealed record Unreadable() : Reply;

public enum ReviewKind
{
    Spec,
    Plan,
    Code,
    Security,
    Final,
    Combined,
    Fix,
}
