using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Authoring;

public sealed partial class ReferenceSpec(
    RepositoryFiles files,
    SolverSessions sessions,
    RunOptions options,
    TextWriter log)
{
    public const string StoreFolder = "spec-references";

    private const int OnlyRun = 1;

    private const int SymptomOnlyTier = 5;

    private const string SpecLimits =
        "Limits of a reference spec, which override the skills' spec format: write only Description, Scope and "
        + "Acceptance criteria, with no Design, Slices or Plan; name no file, class or method that neither the "
        + "ticket nor the project already has.";

    private const string NoCause = " Name no cause of the bug: the ticket gives only the symptom.";

    private const string NotStored = "No reference spec stored, a person has to look";

    private const string PassOn =
        "Give the paragraph above that starts \"Limits of a reference spec\", word for word, to each of your "
        + "review subagents in its prompt.";

    public async Task<bool> CreateMissingAsync(IReadOnlyList<Ticket> tickets, bool isNamed)
    {
        bool areAllStored = true;
        foreach (Ticket ticket in tickets)
        {
            if (File.Exists(ticket.SpecFile))
            {
                await log.WriteLineAsync($"{ticket.Name}: it has a spec.md, which is never overwritten.");
                continue;
            }

            if (!isNamed && IsKept(ticket))
            {
                await LogAsync(
                    ticket,
                    $"{NotStored}: an earlier run that stopped or faulted is kept and not run again without --ticket",
                    RunFolder(ticket));
                areAllStored = false;
                continue;
            }

            areAllStored &= await CreateAsync(ticket);
        }

        return areAllStored;
    }

    private string RunFolder(Ticket ticket) =>
        options.Store.SpecRunFolder(ticket.Name, Reference.SolvingSetup, OnlyRun, options.BuildHost.Place);

    private async Task LogAsync(Ticket ticket, string summary, string folder) =>
        await log.WriteLineAsync($"{ticket.Name}: {summary} (see {StoreFolder}/{options.Store.NameRun(folder)})");

    private bool IsKept(Ticket ticket)
    {
        string folder = RunFolder(ticket);
        bool hasContent = Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();
        return hasContent
            && !(ResultStore.TryReadSpec(folder, out SpecResult? result) && FindFault(result).Length == 0);
    }

    private static string WriteLimits(Ticket ticket) =>
        ticket.Tier == SymptomOnlyTier ? SpecLimits + NoCause : SpecLimits;

    private static string FindFault(SpecResult result)
    {
        if (result.Reply is Blocked blocked)
        {
            return $"the writer replied \"BLOCKED {blocked.What}\"";
        }

        if (result.Reason != FailReason.None)
        {
            return $"the run failed: {result.Reason}";
        }

        return result.ReviewVerdict == ReviewVerdict.Clean
            ? ""
            : $"review {result.ReviewRounds} ended {result.ReviewVerdict}";
    }

    private static string LeaveOutDesignSlicesAndPlan(string spec) =>
        LeftOutSection().Replace(spec.ReplaceLineEndings("\n"), "").TrimEnd() + "\n";

    [GeneratedRegex(
        @"^## +(Design|Slices|Plan)\b.*\n?"
        + @"(^ *(?<fence>`{3,}|~{3,})[^`\n]*\n[\s\S]*?^ *\k<fence>.*\n?|(?!##? |\z).*\n?)*",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    private static partial Regex LeftOutSection();

    private static async Task StoreAsync(Ticket ticket, string spec)
    {
        await using FileStream file = new FileStream(ticket.SpecFile, FileMode.CreateNew);
        await using StreamWriter writer = new StreamWriter(file);
        await writer.WriteAsync(spec);
    }

    private async Task<bool> CreateAsync(Ticket ticket)
    {
        await log.WriteLineAsync($"Reference spec of {ticket.Name}");
        TicketRunOutcome outcome = await WriteAsync(ticket);
        string folder = RunFolder(ticket);
        string fault = outcome is SpecStored stored ? FindFault(stored.Result) : outcome.Summary;
        if (fault.Length == 0)
        {
            string spec = await File.ReadAllTextAsync(Path.Combine(folder, ResultStore.SpecFile));
            await StoreAsync(ticket, LeaveOutDesignSlicesAndPlan(spec));
        }

        string summary = fault.Length == 0
            ? "Reference spec stored"
            : $"{NotStored}: {fault}";
        await LogAsync(ticket, summary, folder);
        return fault.Length == 0;
    }

    private async Task<TicketRunOutcome> WriteAsync(Ticket ticket)
    {
        Func<ModelChoice, Task<LoadedModel>> loadModelAsync = async model =>
            new LoadedModel(await sessions.ResolveModelAsync(model), RunInputs.ModelsOwnContext);
        RunOptions reviewed = options with { MaxReviews = ReviewLoop.ReferenceMaxReviews };
        RoleSessions roles = new RoleSessions(sessions.Runner, loadModelAsync, reviewed);
        ReviewLoop loop = new ReviewLoop(files, roles, reviewed);
        string limits = WriteLimits(ticket);
        SpecRun run = new SpecRun(files, sessions.Runner, loadModelAsync, reviewed)
        {
            BriefAddition = $"{limits}\n\n{PassOn}",
            ReviewAfterSkills = inputs => ReviewAsync(loop, roles, inputs, limits),
        };
        return await new CurrentRuns(sessions.Time, log).RunUnlessCurrentAsync(new RunSlot(
            new ScheduledRun(Reference.SolvingSetup, ticket, OnlyRun),
            RunFolder(ticket),
            Earlier: null,
            CreateKeyAsync: () => run.CreateKeyAsync(ticket, Reference.SolvingSetup),
            RunAsync: () => run.RunAsync(ticket, Reference.SolvingSetup, OnlyRun)));
    }

    private static Task<ReviewOutcome> ReviewAsync(
        ReviewLoop loop,
        RoleSessions roles,
        ReviewInputs inputs,
        string limits)
    {
        bool isToReview = inputs.FirstReply is not Blocked
            && SpecRun.ReadSpec(inputs.Writer.Workspace, inputs.Ticket).Length > 0;
        return isToReview
            ? loop.RunAsync(inputs, asked => AskReviewerAsync(roles, asked, limits))
            : Task.FromResult<ReviewOutcome>(Reviewed.None with { Reply = inputs.FirstReply });
    }

    private static async Task<SessionOutcome> AskReviewerAsync(RoleSessions roles, ReviewInputs inputs, string limits)
    {
        Workspace copy = inputs.Writer.HandOver().Copy.Duplicate(inputs.Record.CreateFolder("review"));
        SkillCopy.PointAtOriginFor(inputs.Setup.ModelOf(Role.Reviewer), copy);
        RoleStart start = new RoleStart(inputs.Ticket, Role.Reviewer, inputs.Setup, copy, CanBuild: true);
        RoleSession reviewer = await roles.OpenAsync(start, inputs.Record);
        string prompt = HandoffPrompts.WriteReview(
            new ReviewAsked(ReviewKind.Spec, Spec: Ticket.LocateSpecInCopy(inputs.Ticket.Name), Range: ""),
            new ReviewerExtras(PushOutput: "", Findings: "")
            {
                TicketLine = $"{WriterBrief.NameTicketLine(inputs.Ticket)}\n\n{limits}",
            });
        return await reviewer.AskAsync(prompt);
    }
}
