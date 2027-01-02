using System.Text.RegularExpressions;

namespace ModelBench.Running;

internal sealed partial record ReviewLine(LineKind Kind, string Raw)
{
    private const string SeverityWord = "(?<severity>critical|important|minor)";

    private const string Symbols = @"(?>[^\p{L}\p{N}|(\[]*)";

    private const string Start =
        "^" + Symbols + @"(findings[*_]*:[*_]*[ \t]*)?(\d+[.)](?>[ \t*_]*))?"
        + @"((finding|issue|problem)(?>[ \t]*#?\d*)(?>[ \t*_]*)(?>[:.)—–-]*)(?>[ \t*_]*)"
        + @"(?=[\[(]?[*_`]*(critical|important|minor)\b))?";

    private const string NotProse = @"(?![ \t*_]*((critical|important|minor)\b|(however|though),))";

    private const string ListMarker = @"([-*+•]|\d+[.)])(?>[ \t]+)";

    private const string FileAndLine = @"[\w./\\-]+\.[a-z]+:\d+([:,-]\d+)*";

    private const string Place = @"[ \t]+`?" + FileAndLine;

    private const string SeverityWords = @"((critical|important|minor)[ \t,/]+((and|or)[ \t]+)?)*";

    private const string Nothing =
        @"(there[ \t]+(are|is)[ \t]+|((i|we)[ \t]+)?(have[ \t]+)?found[ \t]+|(i|we)[ \t]+have[ \t]+)?"
        + @"(none|n/a|nothing|-|—|–|0|no[ \t]+" + SeverityWords + "(issues?|findings?|problems?|bugs?|defects?))"
        + @"([ \t]+((were|was)[ \t]+)?(found|identified|noted|wrong|here|in[ \t]+(the|this)[ \t]+(change|diff|code)))*";

    private const string Rest = @"[*_]*[ \t]*(?<text>[^\s*].*)$";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture;

    public Severity Severity { get; init; }

    public string Found { get; init; } = "";

    public int Indent => Raw.Length - Raw.TrimStart().Length;

    public bool IsListItem => ItemPattern().IsMatch(Raw);

    public bool IsHeading => HeadingPattern().IsMatch(Raw);

    public bool IsTableRow => TableRowPattern().IsMatch(Raw);

    public bool SaysNothing => Found.Length == 0 || NothingPattern().IsMatch(Found);

    public bool IsLooseForm { get; init; }

    public bool HasPlace => PlacePattern().IsMatch(Raw);

    public bool StartsWithPlace => StartingPlacePattern().IsMatch(Raw);

    public bool HasSeverityAndPlace => HasPlace && SeverityWordPattern().IsMatch(Raw);

    public bool CanBeAFinding =>
        Kind != LineKind.Fence && HasText && !SaysNothing && !Raw.TrimEnd(' ', '\t', '*', '_').EndsWith(':');

    public bool HasText => TextPattern().IsMatch(Raw);

    public AnswerPart Part => BoundaryPattern().Match(Raw) switch
    {
        { Success: false } => AnswerPart.None,
        Match part when part.Groups["findings"].Success => AnswerPart.Findings,
        Match part when part.Groups["verdict"].Success => AnswerPart.Verdict,
        _ => AnswerPart.Other,
    };

    public static ReviewLine Read(string rawLine)
    {
        string line = QuotePattern().Replace(rawLine, "");
        return string.IsNullOrWhiteSpace(line)
            ? new ReviewLine(LineKind.Blank, line)
            : ReadLabel(line)
                ?? ReadFinding(line, [WordPattern(), BracketPattern(), BracketAfterPattern()])
                ?? ReadTableFinding(line)
                ?? ReadFinding(line, [PlaceFirstPattern(), SeverityFieldPattern(), SeverityAtEndPattern()])
                    ?.AsLooseForm()
                ?? ReadOther(line);
    }

    public bool StartsDiff => DiffFencePattern().IsMatch(Raw);

    public bool IsField => FieldPattern().IsMatch(Raw);

    public bool OpensAfter(ReviewLine diff) =>
        StartsDiff || (Indent <= diff.Indent && OpeningFencePattern().IsMatch(Raw));

    public bool Closes(ReviewLine opening)
    {
        string mark = ClosingFencePattern().Match(Raw).Groups["mark"].Value;
        string openingMark = DiffFencePattern().Match(opening.Raw).Groups["mark"].Value;
        return Indent <= opening.Indent && mark.StartsWith(openingMark, StringComparison.Ordinal);
    }

    public ReviewLine AsPlain() => this with { Kind = Kind == LineKind.Blank ? LineKind.Blank : LineKind.Plain };

    public ReviewLine WithoutLooseForm() => IsLooseForm ? ReadOther(Raw) : this;

    private ReviewLine AsLooseForm() =>
        this with { IsLooseForm = true, Kind = Found.Length == 0 ? LineKind.Severity : LineKind.Finding };

    private static ReviewLine? ReadLabel(string line)
    {
        Match label = LabelPattern().Match(line);
        return label.Success
            ? new ReviewLine(LineKind.Label, line) { Severity = ReadSeverity(label) }
            : null;
    }

    private static ReviewLine? ReadFinding(string line, Regex[] patterns)
    {
        Match? match = patterns
            .Select(pattern => pattern.Match(line))
            .FirstOrDefault(found => found.Success);
        if (match is null)
        {
            return null;
        }

        string where = match.Groups["where"].Value.Trim(' ', '*', '`');
        string text = match.Groups["text"].Value.Trim();
        return new ReviewLine(LineKind.Finding, line)
        {
            Severity = ReadSeverity(match),
            Found = where.Length == 0 ? text : $"{where}: {text}",
        };
    }

    private static ReviewLine? ReadTableFinding(string line)
    {
        if (!TableRowPattern().IsMatch(line))
        {
            return null;
        }

        string[] cells = [.. line.Split('|').Select(cell => cell.Trim())];
        Match[] severities = [.. cells.Select(cell => SeverityCellPattern().Match(cell)).Where(cell => cell.Success)];
        if (severities is not [Match severity])
        {
            return null;
        }

        IEnumerable<string> told = cells.Where(cell =>
            cell.Length > 0
            && cell != severity.Value
            && !NumberPattern().IsMatch(cell)
            && !NothingPattern().IsMatch(cell));
        return new ReviewLine(LineKind.Finding, line)
        {
            Severity = ReadSeverity(severity),
            Found = string.Join(", ", told),
        };
    }

    private static ReviewLine ReadOther(string line)
    {
        Match item = ItemPattern().Match(line);
        return line switch
        {
            _ when BoundaryPattern().IsMatch(line) => new ReviewLine(LineKind.Boundary, line)
            {
                Found = AfterLabelPattern().Match(line).Value.Trim(' ', '\t', '*', '_'),
            },
            _ when HeadingPattern().IsMatch(line) => new ReviewLine(LineKind.Heading, line)
            {
                Found = HeadingMarkPattern().Replace(line, "").Trim(),
            },
            _ when FencePattern().IsMatch(line) => new ReviewLine(LineKind.Fence, line),
            _ when TableRowPattern().IsMatch(line) => new ReviewLine(LineKind.TableRow, line) { Found = line.Trim() },
            _ when item.Success => new ReviewLine(LineKind.Item, line) { Found = item.Groups["text"].Value.Trim() },
            _ => new ReviewLine(LineKind.Plain, line) { Found = line.Trim() },
        };
    }

    private static Severity ReadSeverity(Match match) =>
        Enum.Parse<Severity>(match.Groups["severity"].Value, ignoreCase: true);

    [GeneratedRegex(
        @"^(?>[ \t]*)(#{1,6}(?>[ \t]*)|" + ListMarker + @")?" + Symbols + @"(\d+[.)](?>[ \t*_]*))?[\[(]?" + SeverityWord
        + @"[\])]?`?([ \t]+(findings?|issues?))?[*_]*([ \t]*\([^()]*\))?[ \t]*:?[*_ \t]*$",
        Options)]
    private static partial Regex LabelPattern();

    [GeneratedRegex(
        Start + SeverityWord + @"\b([ \t]+(findings?|issues?)\b)?"
        + @"([*_`]*[ \t]*[:—–]|[*_`]*[ \t]+-(?=[ \t])|\*+|[*_]*(?=[ \t]*\([^()]*\)[ \t]*:)"
        + @"|[*_]*[ \t]*[,|]" + NotProse + "|(?=" + Place + "))" + Rest,
        Options)]
    private static partial Regex WordPattern();

    [GeneratedRegex(
        Start + @"[(\[][*_]*" + SeverityWord + @"[*_]*[)\]][*_]*([ \t]*[:,—–-])?" + Rest,
        Options)]
    private static partial Regex BracketPattern();

    [GeneratedRegex(
        @"^[ \t]*" + ListMarker + @"(?<where>[^|]{1,120}?)[ \t]*[(\[]" + SeverityWord
        + @"[)\]][*_]*[ \t]*([:—–]|-(?=[ \t]))" + Rest,
        Options)]
    private static partial Regex BracketAfterPattern();

    [GeneratedRegex(
        "^" + Symbols + @"(\d+[.)](?>[ \t*_]*))?(?<where>" + FileAndLine + @")[*_`]*[ \t]*([(\[]" + SeverityWord
        + @"[)\]]|[:,—–-][ \t*_`]*" + SeverityWord + @")[*_`]*[ \t]*([:,—–]|-(?=[ \t]))" + Rest,
        Options)]
    private static partial Regex PlaceFirstPattern();

    [GeneratedRegex(
        "^" + Symbols + @"(\d+[.)](?>[ \t*_]*))?severity[*_`]*[ \t]*[:—–-][*_` \t]*" + SeverityWord
        + @"[*_`]*[ \t]*(([:,—–]|-(?=[ \t]))" + Rest + @"|[.(].*$|$)",
        Options)]
    private static partial Regex SeverityFieldPattern();

    [GeneratedRegex(
        @"^[ \t]*" + ListMarker + @"(?<text>\S.*?)[(\[][*_`]*" + SeverityWord + @"[*_`]*[)\]][*_`. \t]*$",
        Options)]
    private static partial Regex SeverityAtEndPattern();

    [GeneratedRegex(@"^[ \t]*(>[ \t]?)+")]
    private static partial Regex QuotePattern();

    [GeneratedRegex("(?<![\\w./\\\\-])" + FileAndLine, Options)]
    private static partial Regex PlacePattern();

    [GeneratedRegex("^" + Symbols + FileAndLine, Options)]
    private static partial Regex StartingPlacePattern();

    [GeneratedRegex(@"\b" + SeverityWord + @"\b", Options)]
    private static partial Regex SeverityWordPattern();

    [GeneratedRegex(@"[\p{L}\p{N}]")]
    private static partial Regex TextPattern();

    [GeneratedRegex(@"^[ \t]*#+[ \t*_]*(\d+[.)](?>[ \t*_]*))?")]
    private static partial Regex HeadingMarkPattern();

    [GeneratedRegex(@"^[ \t*_`\[(]*" + SeverityWord + @"[ \t*_`\])]*$", Options)]
    private static partial Regex SeverityCellPattern();

    [GeneratedRegex(
        @"^(\([^()]*\)[*_]*[ \t]*:)?[\s(\[*_`]*" + Nothing
        + @"([\s)\]*_`.!]*|[\s*_`.]*\(.*\)\.?|[\s)\]*_`]*([.;][ \t]|[—–]|[ \t]-[ \t]).*)$",
        Options)]
    private static partial Regex NothingPattern();

    [GeneratedRegex(
        @"^([\s#*_`-]*((the|my|final|overall|review)[ \t]+){0,3}(?<verdict>verdict)[*_`]*([ \t]*[:—–]|[ \t]+-|[ \t]*$)"
        + @"|[#*_]*[ \t]*((?<findings>findings)|branches and loops|set aside|not checked)\b"
        + @"([^:]*:|(?>[*_ \t]*)(\([^()]*\)[*_ \t]*)?$))",
        Options)]
    private static partial Regex BoundaryPattern();

    [GeneratedRegex("(?<=^[^:]*:).*$")]
    private static partial Regex AfterLabelPattern();

    [GeneratedRegex(@"^[ \t]*" + ListMarker + @"(?<text>.*)$", Options)]
    private static partial Regex ItemPattern();

    [GeneratedRegex(@"^[ \t]{0,3}#{1,6}[ \t]", Options)]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"^[ \t]*(```|~~~)", Options)]
    private static partial Regex FencePattern();

    [GeneratedRegex(@"^[ \t]*(?<mark>`{3,}|~{3,})[ \t]*diff\b", Options)]
    private static partial Regex DiffFencePattern();

    [GeneratedRegex(@"^[ \t]*(?<mark>`{3,}|~{3,})[ \t]*$", Options)]
    private static partial Regex ClosingFencePattern();

    [GeneratedRegex(@"^[ \t]*(`{3,}|~{3,})[ \t]*[a-z]", Options)]
    private static partial Regex OpeningFencePattern();

    [GeneratedRegex(
        @"^[ \t]*" + ListMarker + @"[*_`]*(files?|lines?|where|location|place|what|problem|issue|description|details"
        + @"|why|impact|reason|evidence|how|(suggested[ \t]+)?fix|suggestion)[*_`]*[ \t]*:",
        Options)]
    private static partial Regex FieldPattern();

    [GeneratedRegex(@"^[ \t]*\|", Options)]
    private static partial Regex TableRowPattern();

    [GeneratedRegex(@"^\d+[.)]?$", Options)]
    private static partial Regex NumberPattern();
}

internal enum AnswerPart
{
    None,
    Findings,
    Verdict,
    Other,
}

internal enum LineKind
{
    Blank,
    Finding,
    Severity,
    Label,
    Boundary,
    Heading,
    Fence,
    TableRow,
    Item,
    Plain,
}
