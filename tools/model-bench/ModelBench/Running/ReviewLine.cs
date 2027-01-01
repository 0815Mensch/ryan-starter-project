using System.Text.RegularExpressions;

namespace ModelBench.Running;

internal sealed partial record ReviewLine(LineKind Kind, string Raw)
{
    private const string SeverityWord = "(?<severity>critical|important|minor)";

    private const string Start =
        @"^[ \t*_#+-]*(findings[*_]*:[*_]*[ \t]*)?(\d+[.)][ \t*_]*)?";

    private const string NotProse = @"(?![ \t*_]*((critical|important|minor)\b|(however|though),))";

    private const string ListMarker = @"([-*+]|\d+[.)])[ \t]+";

    private const string Place = @"[ \t]+`?[\w./\\-]+\.[a-z]+:\d";

    private const string Nothing =
        @"(none|n/a|nothing|-|—|–|0|no[ \t]+((critical|important|minor)[ \t]+)?(issues?|findings?|problems?))"
        + @"([ \t]+(found|identified|noted|here|in[ \t]+(the|this)[ \t]+(change|diff|code)))*";

    private const string Rest = @"[*_]*[ \t]*(?<text>[^\s*].*)$";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture;

    public Severity Severity { get; init; }

    public string Found { get; init; } = "";

    public int Indent => Raw.Length - Raw.TrimStart().Length;

    public bool IsListItem => ItemPattern().IsMatch(Raw);

    public bool IsHeading => HeadingPattern().IsMatch(Raw);

    public bool IsTableRow => TableRowPattern().IsMatch(Raw);

    public bool SaysNothing => Found.Length == 0 || NothingPattern().IsMatch(Found);

    public static ReviewLine Read(string line) =>
        string.IsNullOrWhiteSpace(line)
            ? new ReviewLine(LineKind.Blank, line)
            : ReadLabel(line) ?? ReadFinding(line) ?? ReadTableFinding(line) ?? ReadOther(line);

    private static ReviewLine? ReadLabel(string line)
    {
        Match label = LabelPattern().Match(line);
        return label.Success
            ? new ReviewLine(LineKind.Label, line) { Severity = ReadSeverity(label) }
            : null;
    }

    private static ReviewLine? ReadFinding(string line)
    {
        Match? match = new[] { WordPattern(), BracketPattern(), BracketAfterPattern() }
            .Select(pattern => pattern.Match(line))
            .FirstOrDefault(found => found.Success);
        if (match is null)
        {
            return null;
        }

        string where = match.Groups["where"].Value.Trim(' ', '*');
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
            _ when BoundaryPattern().IsMatch(line) => new ReviewLine(LineKind.Boundary, line),
            _ when HeadingPattern().IsMatch(line) => new ReviewLine(LineKind.Heading, line),
            _ when FencePattern().IsMatch(line) => new ReviewLine(LineKind.Fence, line),
            _ when TableRowPattern().IsMatch(line) => new ReviewLine(LineKind.TableRow, line),
            _ when item.Success => new ReviewLine(LineKind.Item, line) { Found = item.Groups["text"].Value.Trim() },
            _ => new ReviewLine(LineKind.Plain, line),
        };
    }

    private static Severity ReadSeverity(Match match) =>
        Enum.Parse<Severity>(match.Groups["severity"].Value, ignoreCase: true);

    [GeneratedRegex(
        @"^[ \t]*(#{1,6}[ \t]*|" + ListMarker + @")?[*_]*(\d+[.)][ \t*_]*)?[\[(]?" + SeverityWord
        + @"[\])]?([ \t]+(findings?|issues?))?[*_]*([ \t]*\([^()]*\))?[ \t]*:?[*_ \t]*$",
        Options)]
    private static partial Regex LabelPattern();

    [GeneratedRegex(
        Start + SeverityWord + @"\b([ \t]+(findings?|issues?)\b)?"
        + @"([*_]*[ \t]*[:—–]|[*_]*[ \t]+-(?=[ \t])|\*+|[*_]*(?=[ \t]*\([^()]*\)[ \t]*:)"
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

    [GeneratedRegex(@"^[ \t*_`\[(]*" + SeverityWord + @"[ \t*_`\])]*$", Options)]
    private static partial Regex SeverityCellPattern();

    [GeneratedRegex(
        @"^(\([^()]*\)[*_]*[ \t]*:)?[\s(\[*_`]*" + Nothing
        + @"([\s)\]*_`.!]*|[\s*_`.]*\(.*\)\.?|[\s)\]*_`]*([.;][ \t]|[—–]|[ \t]-[ \t]).*)$",
        Options)]
    private static partial Regex NothingPattern();

    [GeneratedRegex(
        @"^([\s#*_`-]*verdict[*_`]*:"
        + @"|[#*_]*[ \t]*(findings|branches and loops|set aside|not checked)\b([^:]*:|[*_ \t]*$))",
        Options)]
    private static partial Regex BoundaryPattern();

    [GeneratedRegex(@"^[ \t]*" + ListMarker + @"(?<text>.*)$", Options)]
    private static partial Regex ItemPattern();

    [GeneratedRegex(@"^[ \t]{0,3}#{1,6}[ \t]", Options)]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"^[ \t]*(```|~~~)", Options)]
    private static partial Regex FencePattern();

    [GeneratedRegex(@"^[ \t]*\|", Options)]
    private static partial Regex TableRowPattern();

    [GeneratedRegex(@"^\d+[.)]?$", Options)]
    private static partial Regex NumberPattern();
}

internal enum LineKind
{
    Blank,
    Finding,
    Label,
    Boundary,
    Heading,
    Fence,
    TableRow,
    Item,
    Plain,
}
