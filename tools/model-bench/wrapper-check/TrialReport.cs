using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelBench.Tests.Mocks;

namespace Tools;

internal static partial class TrialReport
{
    private const int LongestText = 20_000;

    private static readonly string[] ModelPaths = ["/v1/messages", "/v1/responses"];

    public static string DescribeFailure(TrialRecord trial)
    {
        if (trial.Problem.Length > 0)
        {
            return trial.Problem.Trim();
        }

        string sent = string.Concat(trial.Requests.Select(request => request.Request.Body));
        (bool IsWrong, string Reason)[] checks =
        [
            (trial.Exit == WrapperTrial.TimeLimitExit, "it did not end within its time limit"),
            (trial.Requests.Count == 0, "it never reached the mock server"),
            (trial.Written.Trim() != WrapperLaunch.WrittenText, "the file was not written"),
            (trial.CommandOutput.Trim() != WrapperLaunch.CommandResult, "the command was not run"),
            (!HasResultOf(sent, "call_1"), "the result of the file write did not reach the server"),
            (!HasResultOf(sent, "call_2") || !sent.Contains(WrapperLaunch.CommandResult, StringComparison.Ordinal),
                "the result of the command did not reach the server"),
            (trial.Exit != "0", $"it ended with exit code {trial.Exit}"),
            (!trial.Output.Contains(MockModelServer.LastText, StringComparison.Ordinal),
                "the last answer of the server is not in its output"),
        ];
        // One missing step makes all later ones fail, so the first is the reason.
        string reason = checks.FirstOrDefault(check => check.IsWrong, (IsWrong: false, Reason: "")).Reason;
        string lastError = trial.Errors.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault("").Trim();
        return reason.Length == 0 || lastError.Length == 0 ? reason : $"{reason}. Its last error line: {lastError}";
    }

    public static string Describe(TrialRecord trial)
    {
        string failure = DescribeFailure(trial);
        StringBuilder text = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"## {trial.Wrapper}: {(failure.Length == 0 ? "PASS" : "FAIL")}")
            .AppendLine();
        foreach (string fact in ListFacts(trial, failure))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"- {fact}");
        }

        AppendBlock(text, title: "Notes from inside (proxy variables, files written outside)", trial.Notes);
        AppendBlock(text, title: "Network log of sbx (example.com and 1.1.1.1 are the check itself)", trial.NetworkLog);
        AppendBlock(text, title: "Errors it printed", trial.Errors);
        AppendBlock(text, title: "Output", trial.Output);
        return text.ToString();
    }

    private static IEnumerable<string> ListFacts(TrialRecord trial, string failure)
    {
        if (failure.Length > 0)
        {
            yield return $"Why: {failure}";
        }

        if (trial.Duration == TimeSpan.Zero)
        {
            yield break;
        }

        yield return $"Took {trial.Duration.TotalSeconds:0.0} s, exit code {trial.Exit}";
        foreach (TimedRequest request in trial.Requests)
        {
            yield return $"Request after {request.At.TotalSeconds:0.0} s: {request.Request.Path}, "
                + $"{Encoding.UTF8.GetByteCount(request.Request.Body)} bytes";
        }

        string[] beside = [.. trial.Requests.Select(one => one.Request.Path).Where(path => !ModelPaths.Contains(path))];
        yield return $"Requests beside the model calls: {JoinOrNone(beside)}";
        yield return $"Model calls: {trial.Requests.Count - beside.Length} (3 expected)";
        yield return $"Tools it offers: {JoinOrNone(ListTools(trial))}";
        yield return $"Planted files from outside the work folder it loaded: {JoinOrNone(ListLoadedMarks(trial))}";
    }

    private static string JoinOrNone(IEnumerable<string> names)
    {
        string joined = string.Join(", ", names.Distinct(StringComparer.Ordinal));
        return joined.Length == 0 ? "none" : joined;
    }

    private static bool HasResultOf(string sent, string callId) =>
        sent.Contains($"\"tool_use_id\":\"{callId}\"", StringComparison.Ordinal)
        || FunctionCallOutput().Matches(sent).Any(match => match.Value.Contains(callId, StringComparison.Ordinal));

    private static IEnumerable<string> ListTools(TrialRecord trial) =>
        trial.Requests
            .Where(request => ModelPaths.Contains(request.Request.Path))
            .Take(1)
            .SelectMany(request => request.Request.Json.TryGetProperty("tools", out JsonElement tools)
                ? tools.EnumerateArray().Select(ReadToolName)
                : []);

    private static string ReadToolName(JsonElement tool) =>
        tool.TryGetProperty("name", out JsonElement name) ? $"{name}" : $"{tool.GetProperty("type")}";

    private static IEnumerable<string> ListLoadedMarks(TrialRecord trial) =>
        trial.Requests.SelectMany(request => LoadedMark().Matches(request.Request.Body))
            .Select(match => match.Groups["file"].Value);

    private static void AppendBlock(StringBuilder text, string title, string content)
    {
        string shown = content.Length > LongestText ? $"{content[..LongestText]}\n(cut)" : content;
        text.AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"### {title}")
            .AppendLine()
            .AppendLine("~~~~")
            .AppendLine(shown.TrimEnd())
            .AppendLine("~~~~");
    }

    [GeneratedRegex("""\{[^{}]*"function_call_output"[^{}]*""")]
    private static partial Regex FunctionCallOutput();

    [GeneratedRegex(WrapperTrial.Mark + @"(?<file>[^\s""\\<]+)", RegexOptions.ExplicitCapture)]
    private static partial Regex LoadedMark();
}
