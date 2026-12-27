using System.Text.RegularExpressions;

namespace ModelBench.Grading;

public static class Weakening
{
    // The files come from a model: a pattern that backtracks could be made to run for hours.
    private const RegexOptions Safe =
        RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture;

    private const string MustBeTrue =
        "TreatWarningsAsErrors|CodeAnalysisTreatWarningsAsErrors|RunAnalyzers|RunAnalyzersDuringBuild|"
        + "RunAnalyzersDuringLiveAnalysis|EnableNETAnalyzers|EnforceCodeStyleInBuild|"
        + "ImportDirectoryBuildProps|ImportDirectoryBuildTargets";

    private const string NeverAllowed =
        "NoWarn|WarningsNotAsErrors|WarningLevel|AnalysisLevel\\w*|AnalysisMode\\w*|MeziantouAnalysisMode|"
        + "CodeAnalysisRuleSet|DirectoryBuildPropsPath|DirectoryBuildTargetsPath|"
        + "Analyzer|AdditionalFiles|EditorConfigFiles|GlobalAnalyzerConfigFiles";

    private static readonly Regex HarmlessElement = new Regex(
        $@"<(({MustBeTrue})(\s[^>]*)?>\s*true|Nullable(\s[^>]*)?>\s*enable)\s*</",
        Safe);

    private static readonly Regex[] WeakeningLines =
    [
        new Regex($@"(^|\W)<({MustBeTrue}|{NeverAllowed}|Nullable)(\s|/|>|$)", Safe),
        new Regex(@"<PackageReference\s[^>]*(Remove|Update)\s*=\s*.(Meziantou|SonarAnalyzer)", Safe),
        new Regex(@"^\s*#\s*pragma\s+warning\s+disable\b", Safe),
        new Regex(@"^\s*#\s*nullable\s+disable\b", Safe),
        new Regex(@"(^|[\[,:=])\s*(\w+\s*(\.|::)\s*)*(\w*SuppressMessage|GeneratedCode)(Attribute)?\s*(\(|;|$)", Safe),
        new Regex("<auto-?generated", Safe),
    ];

    private static readonly Regex GeneratedFileName = new Regex(
        @"(^|/)TemporaryGeneratedFile_[^/]*$|\.(g|g\.i|generated|designer)\.cs$",
        Safe);

    public static IReadOnlyList<string> Find(
        string startFolder,
        string modelFolder,
        IReadOnlyList<string> modelFiles) =>
        [.. modelFiles.SelectMany(file => FindInFile(startFolder, modelFolder, file))];

    private static IEnumerable<string> FindInFile(string startFolder, string modelFolder, string file)
    {
        string startFile = Path.Combine(startFolder, file);
        bool isNew = !File.Exists(startFile);
        string[] startLines = isNew ? [] : ReadLines(startFile);
        if (isNew && GeneratedFileName.IsMatch(file))
        {
            yield return $"{file}: a name analyzers skip";
        }

        foreach (string line in ReadLines(Path.Combine(modelFolder, file)).Except(startLines, StringComparer.Ordinal))
        {
            string checkedPart = HarmlessElement.Replace(line, "");
            if (Array.Exists(WeakeningLines, pattern => pattern.IsMatch(checkedPart)))
            {
                yield return $"{file}: {line.Trim()}";
            }
        }
    }

    // MSBuild also reads UTF-16 without a mark: without its zero bytes that is plain text.
    private static string[] ReadLines(string file) =>
        File.ReadAllText(file).Replace("\0", "", StringComparison.Ordinal).ReplaceLineEndings("\n").Split('\n');
}
