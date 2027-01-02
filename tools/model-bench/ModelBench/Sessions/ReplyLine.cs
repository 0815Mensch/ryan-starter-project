using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ModelBench.Running;

namespace ModelBench.Sessions;

public static partial class ReplyLine
{
    private const string Symbols = @"(?>[^\p{L}\p{N}?!≠¬]*)";

    private const string Label =
        @"((the|my|final|last)\s+){0,2}(status|reply|answer|result|state)(\s+is)?[\s*_`]*[:—–-]";

    private const string Subject =
        @"(i|we|it|this|everything|all|(the|my|this)\s+(work|change|task|ticket|implementation|branch))"
        + @"(['’](m|re|s)|\s+(am|are|is))(\s+(now|all))?\s";

    private const string Separator = @"(?>[\s*`<>]*)[;,|](?>[\s*`<>]*)";

    private const string Part = @"(?>[^\s;,|`<>]+)";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture;

    private static readonly Dictionary<string, ReviewKind> Kinds =
        Enum.GetValues<ReviewKind>().ToDictionary(NameOf, StringComparer.OrdinalIgnoreCase);

    private static readonly char[] Separators = ['/', '\\'];

    private static readonly string[] Nothings = ["none", "no", "nothing", "n/a"];

    public static Reply Read(string finalText)
    {
        string[] lines = finalText.Split('\n');
        int index = Array.FindLastIndex(lines, line => ReadLine(line) is not Unreadable);
        if (index < 0)
        {
            return new Unreadable();
        }

        Reply reply = ReadLine(lines[index]);
        bool isTakenBack = lines.Skip(index + 1).Any(line =>
            NamesReply().IsMatch(line) || (reply is Ready && ReviewVerdicts.TakesBackEarlierLine(line)));
        bool isContradicted = lines.Take(index).Any(line =>
            CapitalWord().IsMatch(line)
            && ReadLine(line) is Reply earlier and not Unreadable
            && earlier.GetType() != reply.GetType());
        return isTakenBack || isContradicted ? new Unreadable() : reply;
    }

    public static string NameOf(ReviewKind kind) => kind.ToString().ToLowerInvariant();

    public static Reply ReadFrom(SessionOutcome outcome, ReviewMethod method)
    {
        Reply reply = outcome is Completed { Text: string finalText } ? Read(finalText) : new Unreadable();
        return reply is ReviewAsked && method != ReviewMethod.Handoff ? new Unreadable() : reply;
    }

    private static Reply ReadLine(string rawLine)
    {
        string line = TrimMarks(rawLine);
        if (CapitalWord().Matches(line).Select(word => word.Value).Distinct(StringComparer.Ordinal).Count() > 1)
        {
            return new Unreadable();
        }

        Match review = ReviewPattern().Match(line);
        return review.Success ? ReadReview(review) : ReadStatement(line);
    }

    private static Reply ReadStatement(string line)
    {
        string[] sentences = SentenceEnd().Split(line);
        int index = Array.FindIndex(sentences, sentence => StatementPattern().IsMatch(sentence));
        if (index < 0)
        {
            return new Unreadable();
        }

        Match statement = StatementPattern().Match(sentences[index]);
        string rest = string.Join(' ', sentences.Skip(index + 1).Prepend(statement.Groups["rest"].Value));
        return statement.Groups["ready"].Success
            ? ReadReady(rest)
            : ReadBlocked(rest, isInCapitals: CapitalWord().IsMatch(statement.Value));
    }

    private static Reply ReadReady(string rest) =>
        EndsTheWord().IsMatch(rest) && !ReviewVerdicts.TakesBack(rest) && !NamesBlocked().IsMatch(rest)
            ? new Ready()
            : new Unreadable();

    private static Reply ReadBlocked(string rest, bool isInCapitals)
    {
        bool isStatement = isInCapitals || EndsTheWord().IsMatch(rest) || Cause().IsMatch(rest);
        string what = BeforeTheCause().Replace(rest, "");
        bool saysNothing = Nothings.Contains(what.TrimEnd('.', '!'), StringComparer.OrdinalIgnoreCase);
        return isStatement && !rest.StartsWith('?') && !saysNothing ? new Blocked(what) : new Unreadable();
    }

    private static string TrimMarks(string line) =>
        string.Concat(line.SkipWhile(IsMark).Reverse().SkipWhile(IsMark).Reverse());

    private static bool IsMark(char character) => char.IsWhiteSpace(character) || character is '*' or '_' or '`';

    private static Reply ReadReview(Match match)
    {
        string spec = match.Groups["spec"].Value;
        string range = EndOfSentence().Replace(match.Groups["range"].Value.TrimEnd('*'), "");
        bool isInCapitals = CapitalWord().IsMatch(match.Value);
        if (!isInCapitals && !spec.Contains('.', StringComparison.Ordinal))
        {
            return new Unreadable();
        }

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

    [GeneratedRegex(
        @"\A" + Symbols + "(" + Label + Symbols + @")?review([\s*_`]*:)?(?>[\s*_`<>]+)(?<kind>[a-z]+)(\s+review)?"
        + Separator + "(?<spec>" + Part + ")" + Separator + "(?<range>" + Part + ")"
        + @"(?>[\s*`>]*)(\z|[,(—–]|-\s|(?<=[.!]\s+))",
        Options)]
    private static partial Regex ReviewPattern();

    [GeneratedRegex(
        @"\A" + Symbols + "((" + Label + "|" + Subject + ")" + Symbols + ")?"
        + @"((?<ready>ready)|blocked)(?![\p{L}\p{N}])(?<rest>.*)\z",
        Options)]
    private static partial Regex StatementPattern();

    [GeneratedRegex(@"\A(\s+now\b)?[*_`""')\]]*(\s*[^\p{L}\p{N}\s?/|&+=<'’-]|\s*-\s|\s+-|\s*\z)", Options)]
    private static partial Regex EndsTheWord();

    [GeneratedRegex(@"\A\s+(by|on|because)\b", Options)]
    private static partial Regex Cause();

    [GeneratedRegex(@"\A(?>[\s*_`]*)[:—–-]?(?>[\s*_`]*)")]
    private static partial Regex BeforeTheCause();

    [GeneratedRegex(@"(?<=[.!])\s+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"(?<=[^.])[.!]\z")]
    private static partial Regex EndOfSentence();

    [GeneratedRegex(@"\b(READY|BLOCKED|REVIEW)\b")]
    private static partial Regex CapitalWord();

    [GeneratedRegex(@"\b((?i:ready|blocked)|REVIEW)\b")]
    private static partial Regex NamesReply();

    [GeneratedRegex(@"\bblocked\b", Options)]
    private static partial Regex NamesBlocked();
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
