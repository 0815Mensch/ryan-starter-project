using System.Net;
using System.Text.Json;

namespace ModelBench.Sessions;

public abstract record SessionOutcome
{
    private static readonly Dictionary<string, FailReason> LimitsOfTheModel =
        new Dictionary<string, FailReason>(StringComparer.Ordinal)
        {
            ["max_turns"] = FailReason.TurnCap,
            ["prompt_too_long"] = FailReason.ContextLimit,
            ["blocking_limit"] = FailReason.ContextLimit,
        };

    public static SessionOutcome Of(SessionRun run)
    {
        if (run.Process is TimedOut)
        {
            return new ModelFailed(FailReason.TimeCap);
        }

        if (run.Transcript is not { HasUnreadableLines: false, ResultEvent: JsonElement result })
        {
            return new Broken($"The session ended without a whole result. {ReadErrors(run)}");
        }

        JsonElement rateLimit = run.Transcript.RateLimit ?? default;
        if (IsUsageLimit(result, rateLimit))
        {
            return new UsageLimited(DateTimeOffset.FromUnixTimeSeconds(rateLimit.ReadInteger("resetsAt")));
        }

        string end = result.ReadText("terminal_reason");
        if (LimitsOfTheModel.TryGetValue(end, out FailReason reason))
        {
            return new ModelFailed(reason);
        }

        bool isCompleted = end == "completed" && result.Find("is_error").ValueKind == JsonValueKind.False;
        return isCompleted
            ? new Completed(result.ReadText("result"))
            : new Broken($"The session ended with an error. {ReadErrors(run)}");
    }

    private static bool IsUsageLimit(JsonElement result, JsonElement rateLimit) =>
        result.ReadInteger("api_error_status") == (int)HttpStatusCode.TooManyRequests
        && rateLimit.ReadText("status") == "rejected";

    private static string ReadErrors(SessionRun run)
    {
        JsonElement result = run.Transcript.ResultEvent ?? default;
        string[] errors =
        [
            result.ReadText("result"),
            .. result.ReadList("errors").Select(error => error.ToString()),
            run.Process.Errors.Trim(),
        ];
        return string.Join(' ', errors.Where(error => error.Length > 0));
    }
}

public sealed record Completed(string Text) : SessionOutcome;

public sealed record ModelFailed(FailReason Reason) : SessionOutcome;

public sealed record UsageLimited(DateTimeOffset ResetsAt) : SessionOutcome
{
    public static readonly DateTimeOffset UnknownReset = DateTimeOffset.UnixEpoch;
}

public sealed record Broken(string Reason) : SessionOutcome;

public enum FailReason
{
    None,
    TurnCap,
    TimeCap,
    ContextLimit,
    BuildTimeLimit,
    HiddenTestsFailed,
    CheckFailed,
    OutsidePath,
}
