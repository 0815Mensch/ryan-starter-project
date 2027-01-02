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

    public static SessionOutcome Of(SessionRun run) => run.Process switch
    {
        TimedOut => OfTimedOut(run),
        CutShort => new ModelFailed(FailReason.TurnCap),
        _ => OfEnded(run),
    };

    private static SessionOutcome OfTimedOut(SessionRun run)
    {
        JsonElement rateLimit = run.Transcript.RateLimit ?? default;
        if (IsRejected(rateLimit))
        {
            return CreateUsageLimited(rateLimit);
        }

        return run.Transcript.Messages.Count > 0
            ? new ModelFailed(FailReason.TimeCap)
            : new Broken($"The model sent nothing before the time was up. {ReadErrors(run)}") { IsTimedOut = true };
    }

    private static SessionOutcome OfEnded(SessionRun run)
    {
        if (run.Transcript is not { HasUnreadableLines: false, ResultEvent: JsonElement result })
        {
            return new Broken($"The session ended without a whole result. {ReadErrors(run)}");
        }

        JsonElement rateLimit = run.Transcript.RateLimit ?? default;
        bool wasRefused = result.ReadInteger("api_error_status") == (int)HttpStatusCode.TooManyRequests;
        if (wasRefused && IsRejected(rateLimit))
        {
            return CreateUsageLimited(rateLimit);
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

    private static bool IsRejected(JsonElement rateLimit) => rateLimit.ReadText("status") == "rejected";

    private static UsageLimited CreateUsageLimited(JsonElement rateLimit) =>
        new UsageLimited(DateTimeOffset.FromUnixTimeSeconds(rateLimit.ReadInteger("resetsAt")));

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

public sealed record ModelFailed(FailReason Reason) : SessionOutcome
{
    public bool IsWorkTooLargeToRead => Reason is FailReason.DiskFull or FailReason.SizeLimit;
}

public sealed record GuardHole(IReadOnlyList<string> Calls) : SessionOutcome
{
    public string Message => $"Nothing stored, a hole in the guard let through: {string.Join(", ", Calls)}";
}

public sealed record UsageLimited(DateTimeOffset ResetsAt) : SessionOutcome
{
    public static readonly DateTimeOffset UnknownReset = DateTimeOffset.UnixEpoch;
}

public sealed record Broken(string Reason) : SessionOutcome
{
    public bool IsTimedOut { get; init; }
}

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
    ModelError,
    WrapperError,
    NoSpec,
    OutputLimit,
    DiskFull,
    SizeLimit,
}
