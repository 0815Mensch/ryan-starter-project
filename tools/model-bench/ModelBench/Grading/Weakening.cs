using System.Text.RegularExpressions;

namespace ModelBench.Grading;

public static class Weakening
{
    // The files come from a model: a pattern that backtracks could be made to run for hours.
    private const RegexOptions Safe =
        RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture;

    private const string InsideTag = """("[^"]*"|'[^']*'|[^>"'])*""";

    private const string NeverAllowed =
        "NoWarn|WarningsNotAsErrors|WarningLevel|AnalysisLevel\\w*|AnalysisMode\\w*|MeziantouAnalysisMode|"
        + "CompilerResponseFile|NoConfig|CscToolPath|CscToolExe|"
        + "CodeAnalysisRuleSet|DirectoryBuildPropsPath|DirectoryBuildTargetsPath|"
        + "Analyzer|AdditionalFiles|EditorConfigFiles|GlobalAnalyzerConfigFiles";

    private static readonly Dictionary<string, string> OnlyAllowedValues =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["TreatWarningsAsErrors"] = "true",
            ["CodeAnalysisTreatWarningsAsErrors"] = "true",
            ["RunAnalyzers"] = "true",
            ["RunAnalyzersDuringBuild"] = "true",
            ["RunAnalyzersDuringLiveAnalysis"] = "true",
            ["EnableNETAnalyzers"] = "true",
            ["EnforceCodeStyleInBuild"] = "true",
            ["ImportDirectoryBuildProps"] = "true",
            ["ImportDirectoryBuildTargets"] = "true",
            ["Nullable"] = "enable",
        };

    private static readonly Regex Element = new Regex(
        $@"(^|\W)<(?<name>{NeverAllowed}|{string.Join('|', OnlyAllowedValues.Keys)})\b{InsideTag}(>(?<value>[^<]*))?",
        Safe);

    private static readonly Regex ChangedPackage = new Regex(
        $@"<PackageReference\s{InsideTag}\b(Remove|Update)\s*=[^>]*",
        Safe);

    private static readonly Regex CompiledFiles = new Regex("""<(Compile|Csc)\s|["']Compile["']""", Safe);

    private static readonly Regex ProjectElement = new Regex(@"<Project\b", Safe);

    private static readonly Regex[] CodeLines =
    [
        new Regex(@"^\s*#\s*pragma\s+warning\s+disable\b", Safe),
        new Regex(@"^\s*#\s*nullable\s+disable\b", Safe),
        new Regex(
            @"(^|[\[,:=])\s*(@?\w+\s*(\.|::)\s*)*@?(\w*SuppressMessage|GeneratedCode)(Attribute)?\s*(\(|;|$)",
            Safe),
        new Regex("<auto-?generated", Safe),
    ];

    private static readonly Regex GeneratedFileName = new Regex(
        @"(^|/)TemporaryGeneratedFile_[^/]*$|\.(g|g\.i|generated|designer)\.cs$",
        Safe);

    public static IReadOnlyList<string> Find(
        string startFolder,
        string modelFolder,
        IReadOnlyList<string> modelFiles)
    {
        bool areFilesCompiledByName = modelFiles.Any(
            file => CompiledFiles.IsMatch(ReadText(Path.Combine(modelFolder, file))));
        IEnumerable<string> read = modelFiles.Where(
            file => areFilesCompiledByName
                || !IsDocument(file)
                || ProjectElement.IsMatch(ReadText(Path.Combine(modelFolder, file))));
        return [.. read.SelectMany(file => FindInFile(startFolder, modelFolder, file))];
    }

    private static bool IsDocument(string file) => file.EndsWith(".md", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> FindInFile(string startFolder, string modelFolder, string file)
    {
        string startFile = Path.Combine(startFolder, file);
        bool isNew = !File.Exists(startFile);
        if (isNew && GeneratedFileName.IsMatch(file))
        {
            yield return $"{file}: a name analyzers skip";
        }

        string[] known = isNew ? [] : [.. ListWeakenings(ReadText(startFile))];
        IEnumerable<string> added = ListWeakenings(ReadText(Path.Combine(modelFolder, file)))
            .GroupBy(found => found, StringComparer.Ordinal)
            .Where(same => same.Count() > known.Count(old => old == same.Key))
            .Select(same => same.Key);
        foreach (string found in added)
        {
            yield return $"{file}: {found}";
        }
    }

    private static IEnumerable<string> ListWeakenings(string text) =>
    [
        .. text.Split('\n').Where(IsWeakeningCode).Select(line => line.Trim()),
        .. Element.Matches(text).Where(match => !HasAllowedValue(match)).Select(FormatOnOneLine),
        .. ChangedPackage.Matches(text).Select(FormatOnOneLine),
    ];

    private static bool IsWeakeningCode(string line) => Array.Exists(CodeLines, pattern => pattern.IsMatch(line));

    private static bool HasAllowedValue(Match element) =>
        OnlyAllowedValues.TryGetValue(element.Groups["name"].Value, out string? allowed)
        && string.Equals(element.Groups["value"].Value.Trim(), allowed, StringComparison.OrdinalIgnoreCase);

    private static string FormatOnOneLine(Match match) => match.Value.Replace('\n', ' ').Trim();

    // MSBuild also reads UTF-16 without a mark: without its zero bytes that is plain text.
    private static string ReadText(string file) =>
        File.ReadAllText(file).Replace("\0", "", StringComparison.Ordinal).ReplaceLineEndings("\n");
}
