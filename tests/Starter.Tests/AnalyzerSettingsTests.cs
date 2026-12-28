using System.Text.RegularExpressions;

namespace Starter.Tests;

public sealed class AnalyzerSettingsTests
{
    private const string GlobalConfig = "Analyzers.globalconfig";

    private const string BuildProperties = "Directory.Build.props";

    private const string BenchmarkRuleList = "tools/model-bench/ModelBench/Copies/RepositoryFiles.cs";

    private const string SwitchedOff = "none";

    private const string FailsTheBuild = "warning";

    private static readonly string[] SwitchedOffBeforeTheMove = ["S3267", "S2325"];

    [Fact]
    public void Assert_the_build_settings_switch_off_the_moved_rules_and_no_other()
    {
        IEnumerable<string> switchedOff = ReadEditorConfigs()
            .Append(GlobalConfig)
            .SelectMany(ReadSeverities)
            .Where(severity => severity.Value == SwitchedOff && Regex.IsMatch(severity.Id, @"^S\d+$"))
            .Select(severity => severity.Id);

        Assert.Equal(
            MovedRules.All.Select(rule => rule.SonarId).Concat(SwitchedOffBeforeTheMove).Order(),
            switchedOff.Distinct().Order());
    }

    [Fact]
    public void Assert_every_replacement_is_a_warning()
    {
        IEnumerable<RuleSeverity> warnings = ReadSeverities(GlobalConfig)
            .Where(severity => severity.Value == FailsTheBuild);

        Assert.Empty(FindReplacementIds().Except(warnings.Select(severity => severity.Id)));
    }

    [Fact]
    public void Assert_no_key_stands_twice_in_the_analyzer_settings()
    {
        IEnumerable<string> repeatedKeys = Regex
            .Matches(ReadText(GlobalConfig), @"^[ \t]*(?<key>[^#;\s=]+)[ \t]*=", RegexOptions.Multiline)
            .GroupBy(match => match.Groups["key"].Value, StringComparer.OrdinalIgnoreCase)
            .Where(sameKey => sameKey.Count() > 1)
            .Select(sameKey => sameKey.Key);

        Assert.Empty(repeatedKeys);
    }

    [Fact]
    public void Assert_no_editorconfig_gives_a_moved_or_replacement_rule_another_severity()
    {
        Dictionary<string, string> expected = FindReplacementIds()
            .Select(id => new RuleSeverity(id, FailsTheBuild))
            .Concat(MovedRules.All.Select(rule => new RuleSeverity(rule.SonarId, SwitchedOff)))
            .ToDictionary(severity => severity.Id, severity => severity.Value);

        IEnumerable<RuleSeverity> contradictions = ReadEditorConfigs()
            .SelectMany(ReadSeverities)
            .Where(severity => expected.TryGetValue(severity.Id, out string? value) && value != severity.Value);

        Assert.Empty(contradictions);
    }

    [Fact]
    public void Assert_every_build_rule_file_is_copied_to_a_tool_build()
    {
        string[] ruleFiles = Regex
            .Matches(ReadText(BuildProperties), @"\$\(MSBuildThisFileDirectory\)(?<name>[^""]+)")
            .Select(match => match.Groups["name"].Value)
            .ToArray();
        string benchmarkList = ReadText(BenchmarkRuleList);

        Assert.NotEmpty(ruleFiles);
        Assert.Empty(ruleFiles.Except(StarterRules.FileNames));
        Assert.All(ruleFiles, file => Assert.Contains($"\"{file}\"", benchmarkList));
    }

    private static IEnumerable<string> FindReplacementIds() =>
        MovedRules.All.SelectMany(rule => rule.ReplacementIds).Distinct();

    private static string[] ReadEditorConfigs()
    {
        ProgramRun run = GitProgram.Run(Repository.FindRoot(), "", "ls-files", "-z", "*.editorconfig");
        Assert.True(run.ExitCode == 0, run.Errors);
        return run.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    private static IEnumerable<RuleSeverity> ReadSeverities(string file) => Regex
        .Matches(
            ReadText(file),
            @"^[ \t]*dotnet_diagnostic\.(?<id>\w+)\.severity[ \t]*=[ \t]*(?<value>\w+)",
            RegexOptions.Multiline)
        .Select(match => new RuleSeverity(match.Groups["id"].Value, match.Groups["value"].Value));

    private static string ReadText(string file) => File.ReadAllText(Path.Combine(Repository.FindRoot(), file));

    private sealed record RuleSeverity(string Id, string Value);
}
