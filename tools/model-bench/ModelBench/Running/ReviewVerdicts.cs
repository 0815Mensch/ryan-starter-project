using System.Text.RegularExpressions;

namespace ModelBench.Running;

public static partial class ReviewVerdicts
{
    private const string Symbols = @"(?>[^\p{L}\p{N}?!≠¬\[]*(\[(?=\S)[^\p{L}\p{N}?!≠¬\[]*)*)";

    private const string Label =
        @"\A" + Symbols + @"(\d+[.)]\s*)?((the|my|final|overall|review)\s+){0,3}verdict(?![\p{L}\p{N}])" + Symbols;

    private const string Subject =
        @"(((the|this)\s+(change|code|diff|spec|plan|work|fix|implementation)\s+is|it\s+is|it['’]s|is)\s)?";

    private const string Verdict =
        @"(?<not>not[\s*_`""'-]+((yet|quite|fully|entirely|completely)[\s*_`]+)?)?clean(?![\p{L}\p{N}])";

    private const string LeftOut = @"((but|only|actually|well)\b(?>[\W_]*))";

    private const string StrongCondition =
        @"(unless|until|provided|assuming|pending|as\s+long\s+as|as\s+soon\s+as|subject\s+to|on\s+condition)\b";

    private const string Condition = @"((or|if|once|when|after)\b|" + StrongCondition + ")";

    private const string BareNo =
        @"((i\s+am|i['’]m|it\s+is|it['’]s|the\s+work\s+is)\s+)?"
        + @"(no|false|not(\s+(really|quite|yet|ready|done|finished))*)"
        + @"[*_`]*\s*(\z|[.,;!?)—–…]|-(?!\w))";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture;

    public static ReviewVerdict FindLast(string text)
    {
        string[] lines = [.. text.Split('\n').Where(line => HasText().IsMatch(line))];
        return Enumerable.Range(1, lines.Length)
            .Select(fromEnd => ReadLine(lines, lines.Length - fromEnd))
            .FirstOrDefault(verdict => verdict != ReviewVerdict.Unreadable, ReviewVerdict.Unreadable);
    }

    internal static bool TakesBack(string remark) => TakenBack().IsMatch(remark);

    internal static bool TakesBackEarlierLine(string line) => EarlierLineTakenBack().IsMatch(line);

    private static ReviewVerdict ReadLine(string[] lines, int index)
    {
        Match labelled = LabelledVerdict().Match(lines[index]);
        if (labelled.Success)
        {
            return ReadVerdict(labelled);
        }

        bool isUnderLabel = index > 0 && LabelOnly().IsMatch(lines[index - 1]);
        if (isUnderLabel)
        {
            return ReadVerdict(UnlabelledVerdict().Match(lines[index]));
        }

        return index == lines.Length - 1 ? ReadVerdict(VerdictOnly().Match(lines[index])) : ReviewVerdict.Unreadable;
    }

    private static ReviewVerdict ReadVerdict(Match match)
    {
        string rest = match.Groups["rest"].Value;
        return match switch
        {
            { Success: false } => ReviewVerdict.Unreadable,
            _ when match.Groups["not"].Success =>
                OffersClean().IsMatch(rest) ? ReviewVerdict.Unreadable : ReviewVerdict.NotClean,
            _ => EndsTheWord().IsMatch(rest) && !IsTakenBack(rest) ? ReviewVerdict.Clean : ReviewVerdict.Unreadable,
        };
    }

    private static bool IsTakenBack(string remark)
    {
        bool hasException = ExceptionWord().IsMatch(remark) && !MinorWord().IsMatch(remark);
        bool isContradicted = WithWorseThanMinor().IsMatch(remark) || SaysNotClean().IsMatch(remark);
        return hasException || isContradicted || TakesBack(remark) || UnderCondition().IsMatch(remark);
    }

    [GeneratedRegex(@"[\p{L}\p{N}]")]
    private static partial Regex HasText();

    [GeneratedRegex(Label + Subject + Symbols + Verdict + "(?<rest>.*)", Options)]
    private static partial Regex LabelledVerdict();

    [GeneratedRegex(Label + @"\z", Options)]
    private static partial Regex LabelOnly();

    [GeneratedRegex(@"\A" + Symbols + Subject + Symbols + Verdict + "(?<rest>.*)", Options)]
    private static partial Regex UnlabelledVerdict();

    [GeneratedRegex(@"\A" + Symbols + Verdict + @"(?<rest>[^\p{L}\p{N}?]*)\z", Options)]
    private static partial Regex VerdictOnly();

    [GeneratedRegex(
        @"\A([*_`""')\]]*(\s*[^\p{L}\p{N}\s?/|&+=<'’-]|\s*-\s|\s+-|[\s|]*\z)"
        + @"|[*_`]*\s+(overall|now|and\s+ready|with\s+no|with\s[^.;]*\bminor)\b)",
        Options)]
    private static partial Regex EndsTheWord();

    [GeneratedRegex(@"\A(?>[\W_]*)(or\b|(now\s+)?clean\b)", Options)]
    private static partial Regex OffersClean();

    [GeneratedRegex(@"\bnot[\W_]{1,5}clean\b", Options)]
    private static partial Regex SaysNotClean();

    [GeneratedRegex(
        @"\b(" + StrongCondition + @"|(but|only|except)\s+(or|if|once|when|after)\b)",
        Options)]
    private static partial Regex UnderCondition();

    [GeneratedRegex(
        @"\A(?>.*?\b(with|except)\b).*"
        + @"(?<!\b(no|nothing)\s+((new|open|remaining|other|further|more)[\s()]+((and|or)\s+)?){0,3}"
        + @"((critical|important|minor)[\s,/]+((and|or)\s+)?){0,2})\b(critical|important)\b",
        Options)]
    private static partial Regex WithWorseThanMinor();

    [GeneratedRegex(@"\bexcept\b", Options)]
    private static partial Regex ExceptionWord();

    [GeneratedRegex(@"\bminor\b", Options)]
    private static partial Regex MinorWord();

    [GeneratedRegex(@"\A(?>[\W_]*)(?>" + LeftOut + "*)(" + Condition + "|" + BareNo + ")", Options)]
    private static partial Regex TakenBack();

    [GeneratedRegex(
        @"\A(?>[\W_]*)((?>" + LeftOut + "*)" + BareNo + @"|(?>((but|actually|well)\b(?>[\W_]*))+)" + Condition + ")",
        Options)]
    private static partial Regex EarlierLineTakenBack();
}

public sealed record ReviewPass(string Kind, ReviewVerdict Verdict)
{
    public bool IsFixConfirmed { get; init; }
}

public enum ReviewVerdict
{
    None,
    Clean,
    NotClean,
    Unreadable,
}
