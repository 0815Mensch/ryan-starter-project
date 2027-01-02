using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Authoring;

public sealed class Reference(RepositoryFiles files, SolverSessions sessions, RunOptions options, TextWriter log)
{
    public const string StoreFolder = "references";

    private const int OnlyRun = 1;

    public static readonly Setup SolvingSetup = Setup.Parse("fable@high+skills-continuous");

    private readonly Grader _grader = new Grader(files, options.BuildHost) { Disk = options.Disk };

    public async Task<bool> CreateOrDeleteAllAsync(IReadOnlyList<Ticket> tickets)
    {
        List<ReferenceResult> results = [];
        foreach (Ticket ticket in tickets)
        {
            await log.WriteLineAsync($"Reference of {ticket.Name}");
            ReferenceResult result = await CreateOrDeleteAsync(ticket);
            string run = options.Store.NameRun(LocateRun(ticket));
            await log.WriteLineAsync($"{ticket.Name}: {result.Summary} (see {StoreFolder}/{run})");
            results.Add(result);
        }

        return results.TrueForAll(result => result is Accepted);
    }

    public async Task<ReferenceResult> CreateOrDeleteAsync(Ticket ticket)
    {
        ReferenceResult result = await SolveAsync(ticket);
        if (result is Accepted accepted)
        {
            await File.WriteAllTextAsync(ticket.ReferenceDiff, accepted.Diff);
            await File.WriteAllTextAsync(ticket.FinalSpecFile, accepted.FinalSpec);
        }
        else
        {
            File.Delete(ticket.ReferenceDiff);
            File.Delete(ticket.FinalSpecFile);
        }

        return result;
    }

    private static string FindFault(RunResult run)
    {
        if (run.Reply is Blocked blocked)
        {
            return $"the solver replied \"BLOCKED {blocked.What}\"";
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

    private async Task<ReferenceResult> SolveAsync(Ticket ticket)
    {
        TicketRun run = new TicketRun(
            files,
            sessions.Runner,
            sessions.ResolveModelAsync,
            options with
            {
                ReviewerAfterSkills = new WithReviewer(SolvingSetup.Writer),
                MaxReviews = ReviewLoop.ReferenceMaxReviews,
            });
        RepeatedRuns runs = new RepeatedRuns(run, options, sessions.Time, log);
        return await runs.RunAsync(ticket, SolvingSetup, OnlyRun) is [RunResult result]
            ? await JudgeAsync(ticket, result)
            : throw new InvalidOperationException($"{ticket.Name}: stopped, its reference is left as it was.");
    }

    private async Task<ReferenceResult> JudgeAsync(Ticket ticket, RunResult run)
    {
        string fault = FindFault(run);
        if (fault.Length > 0)
        {
            return new Rejected(fault);
        }

        string change = options.Store.ReadChange(run);
        string diff = CodeChange.KeepCode(change);
        if (diff.Length == 0)
        {
            return new Rejected("nothing under src/ or tests/ is changed");
        }

        string finalSpec = await ReadFinalSpecAsync(ticket, change);
        string specFault = FinalSpec.FindFault(ticket.SpecText, finalSpec);
        if (specFault.Length > 0)
        {
            return new Rejected($"the finalized spec of the solving run cannot be stored: {specFault}");
        }

        FailReason alone = await GradeAloneAsync(ticket, diff);
        return alone == FailReason.None
            ? new Accepted(diff, finalSpec)
            : new Rejected($"without the files outside src/ and tests/ the change fails: {alone}");
    }

    private async Task<string> ReadFinalSpecAsync(Ticket ticket, string change)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("reference-spec-file");
        Workspace copy = Workspace.Create(files, ticket, folder, spec: StartSpec.Approved);
        string section = FinalSpec.KeepChangeOfSpec(change, ticket.Name);
        if (section.Length > 0)
        {
            string diffFile = Path.Combine(folder.Path, "final-spec.diff");
            await File.WriteAllTextAsync(diffFile, section);
            copy.Apply(diffFile);
        }

        string written = Path.Combine(copy.Root, Ticket.LocateSpecInCopy(ticket.Name));
        return File.Exists(written) ? (await File.ReadAllTextAsync(written)).ReplaceLineEndings("\n") : "";
    }

    private async Task<FailReason> GradeAloneAsync(Ticket ticket, string diff)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("reference");
        Workspace copy = Workspace.Create(files, ticket, folder, spec: StartSpec.Approved);
        string diffFile = Path.Combine(folder.Path, "reference.diff");
        await File.WriteAllTextAsync(diffFile, diff);
        copy.Apply(diffFile);
        TimeSpan buildLimit = TimeSpan.FromMinutes(options.Limits.BuildMinutes);
        Grade grade = await _grader.GradeAsync(ticket, copy, buildLimit);
        return grade.FailReason;
    }
}

public sealed record SolverSessions(
    ISessionRunner Runner,
    Func<ModelChoice, Task<string>> ResolveModelAsync,
    TimeProvider Time);

public abstract record ReferenceResult(string Summary);

public sealed record Accepted(string Diff, string FinalSpec) : ReferenceResult("Reference stored");

public sealed record Rejected(string Why)
    : ReferenceResult($"No reference stored, a person has to look: {Why}");
