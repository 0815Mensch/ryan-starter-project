using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Authoring;

public sealed class Reference(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    RunOptions options,
    TextWriter log)
{
    public const string StoreFolder = "references";

    private const int OnlyRun = 1;

    public static readonly Setup SolvingSetup = Setup.Parse("fable@high/fable@high+skills");

    private readonly Grader _grader = new Grader(files, options.BuildHost);

    public async Task<bool> AreCreatedAsync(IReadOnlyList<Ticket> tickets)
    {
        List<ReferenceResult> results = [];
        foreach (Ticket ticket in tickets)
        {
            await log.WriteLineAsync($"Reference of {ticket.Name}");
            ReferenceResult result = await CreateAsync(ticket);
            string run = options.Store.NameRun(LocateRun(ticket));
            await log.WriteLineAsync($"{ticket.Name}: {result.Summary} (see {StoreFolder}/{run})");
            results.Add(result);
        }

        return results.TrueForAll(result => result is Accepted);
    }

    public async Task<ReferenceResult> CreateAsync(Ticket ticket)
    {
        ResultStore.EmptyRun(LocateRun(ticket));
        BlockedWatch watch = new BlockedWatch(sessions);
        TicketRun run = new TicketRun(files, watch, resolveModelAsync, options);
        TicketRunOutcome outcome = await run.RunAsync(ticket, SolvingSetup, OnlyRun);
        if (outcome is not Stored stored)
        {
            throw new InvalidOperationException($"{ticket.Name}: {outcome.Summary} Its reference is left as it was.");
        }

        ReferenceResult result = await JudgeAsync(ticket, stored.Result, watch.Reply);
        if (result is Accepted accepted)
        {
            await File.WriteAllTextAsync(ticket.ReferenceDiff, accepted.Diff);
        }
        else
        {
            File.Delete(ticket.ReferenceDiff);
        }

        return result;
    }

    private static string FindFault(RunResult run, string blocked)
    {
        if (blocked.Length > 0)
        {
            return $"the solver replied \"{blocked}\"";
        }

        if (run.Reason != FailReason.None)
        {
            return $"the run failed: {run.Reason}";
        }

        return run.ReviewVerdict == nameof(ReviewVerdict.Clean)
            ? ""
            : $"review {run.ReviewRounds} ended {run.ReviewVerdict}";
    }

    private string LocateRun(Ticket ticket) =>
        options.Store.RunFolder(ticket.Name, SolvingSetup, OnlyRun, options.BuildHost.Place);

    private async Task<ReferenceResult> JudgeAsync(Ticket ticket, RunResult run, string blocked)
    {
        string fault = FindFault(run, blocked);
        if (fault.Length > 0)
        {
            return new Rejected(fault);
        }

        string diff = CodeChange.KeepCode(options.Store.ReadChange(run));
        if (diff.Length == 0)
        {
            return new Rejected("nothing under src/ or tests/ is changed");
        }

        FailReason alone = await GradeAloneAsync(ticket, diff);
        return alone == FailReason.None
            ? new Accepted(diff)
            : new Rejected($"without the files outside src/ and tests/ the change fails: {alone}");
    }

    private async Task<FailReason> GradeAloneAsync(Ticket ticket, string diff)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("reference");
        Workspace copy = Workspace.Create(files, ticket, folder);
        string diffFile = Path.Combine(folder.Path, "reference.diff");
        await File.WriteAllTextAsync(diffFile, diff);
        copy.Apply(diffFile);
        TimeSpan buildLimit = TimeSpan.FromMinutes(options.Limits.BuildMinutes);
        Grade grade = await _grader.GradeAsync(ticket, copy, buildLimit);
        return grade.FailReason;
    }

    private sealed class BlockedWatch(ISessionRunner sessions) : ISessionRunner
    {
        public string Reply { get; private set; } = "";

        public async Task<SessionRun> RunAsync(SessionRequest request)
        {
            SessionRun run = await sessions.RunAsync(request);
            if (request.Role == Role.Writer && SessionOutcome.Of(run) is Completed completed)
            {
                string last = completed.Text.TrimEnd().Split('\n')[^1].Trim();
                Reply = last.StartsWith("BLOCKED", StringComparison.Ordinal) ? last : Reply;
            }

            return run;
        }
    }
}

public abstract record ReferenceResult(string Summary);

public sealed record Accepted(string Diff) : ReferenceResult("Reference stored");

public sealed record Rejected(string Why)
    : ReferenceResult($"No reference stored, a person has to look: {Why}");
