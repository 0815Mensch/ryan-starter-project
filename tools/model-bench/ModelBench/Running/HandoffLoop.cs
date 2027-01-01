using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class HandoffLoop(RepositoryFiles files, RoleSessions sessions, RunOptions options)
{
    private const string CheckFile = "check.txt";

    private const string LastCommit = "HEAD~1..HEAD";

    private static readonly ReviewKind[] KindsWithoutCheck =
        [ReviewKind.Spec, ReviewKind.Plan, ReviewKind.Security];

    private readonly Grader _grader = new Grader(files, options.BuildHost);

    public bool IsSpecTest { get; init; }

    public async Task<ReviewOutcome> RunAsync(ReviewInputs inputs)
    {
        Reviewed last = Reviewed.None with { Reply = inputs.FirstReply };
        PastReview past = PastReview.None;
        while (last.Reply is ReviewAsked asked)
        {
            Workspace work = inputs.Writer.HandOver().Copy;
            SessionOutcome review = await AskReviewerAsync(inputs, new Handover(asked, work, past));
            if (review is not Completed { Text: string text })
            {
                return new Ended(last.Rounds, last.Verdict, review) { Reply = last.Reply };
            }

            last = new Reviewed(last.Rounds + 1, ReviewVerdicts.Read(text)) { Reply = last.Reply };
            if (string.IsNullOrWhiteSpace(text))
            {
                return last;
            }

            past = new PastReview(past.FindKindBehindFixes(asked), ReviewPrompts.MakePathsRelative(text).Trim(), work);
            SessionOutcome written = await WriteOnAsync(inputs, asked.Kind, past.Findings);
            last = last with { Reply = ReplyLine.ReadFrom(written, inputs.Setup.Method) };
            if (written is not Completed)
            {
                return new Ended(last.Rounds, last.Verdict, written) { Reply = last.Reply };
            }
        }

        return last;
    }

    private async Task<SessionOutcome> WriteOnAsync(ReviewInputs inputs, ReviewKind kind, string findings)
    {
        RoleSession writer = await sessions.OpenAsync(
            RoleStart.OfWriter(inputs.Ticket, inputs.Setup, inputs.Writer.Workspace),
            inputs.Record);
        return await writer.AskAsync(HandoffPrompts.WriteNext(WriteBrief(inputs), kind, findings));
    }

    private string WriteBrief(ReviewInputs inputs) =>
        IsSpecTest
            ? WriterBrief.WriteSpec(files, inputs.Ticket, inputs.Setup, options.BuildHost.Place)
            : WriterBrief.Write(files, inputs.Ticket, inputs.Setup, options.BuildHost.Place);

    private async Task<SessionOutcome> AskReviewerAsync(ReviewInputs inputs, Handover handover)
    {
        int reviewersBefore = inputs.Record.ReviewerSessions;
        SessionOutcome review = await ReviewAsync(inputs, handover);
        if (inputs.Record.ReviewerSessions > reviewersBefore)
        {
            ReviewVerdict verdict = review is Completed { Text: string text }
                ? ReviewVerdicts.FindLast(text)
                : ReviewVerdict.Unreadable;
            inputs.Record.AddAskedReview(new ReviewPass(ReplyLine.NameOf(handover.Asked.Kind), verdict));
        }

        return review;
    }

    private async Task<SessionOutcome> ReviewAsync(ReviewInputs inputs, Handover handover)
    {
        TemporaryFolder folder = inputs.Record.CreateFolder("review");
        bool isTakenOver = inputs.Setup.Writer.IsLocal && !inputs.Setup.ModelOf(Role.Reviewer).IsLocal;
        Workspace copy = isTakenOver
            ? CommitChange(handover, folder)
            : DuplicateWithHistory(inputs, folder);
        string checkFile = await WriteCheckAsync(inputs.Ticket, inputs.Record, handover, copy);
        RoleStart start = new RoleStart(
            inputs.Ticket,
            Role.Reviewer,
            inputs.Setup,
            copy,
            CanBuild: !inputs.Setup.Writer.IsLocal)
        {
            Skills = SkillSet.WithoutSubagents,
        };
        RoleSession reviewer = await sessions.OpenAsync(start, inputs.Record);
        return await reviewer.AskAsync(HandoffPrompts.WriteReview(
            isTakenOver ? handover.NameLastCommit(LastCommit) : handover.Asked,
            new ReviewerExtras(PushOutput: checkFile, Findings: handover.Past.Findings)
            {
                TicketLine = NameTicketFor(inputs.Ticket, handover),
            }));
    }

    private string NameTicketFor(Ticket ticket, Handover handover) =>
        IsSpecTest && handover.Past.FindKindBehindFixes(handover.Asked) == ReviewKind.Spec
            ? WriterBrief.NameTicketLine(ticket)
            : "";

    private static Workspace DuplicateWithHistory(ReviewInputs inputs, TemporaryFolder folder)
    {
        Workspace written = inputs.Writer.Workspace;
        Workspace copy = written.CreateStartIn(folder);
        SkillCopy.PointAtOriginFor(inputs.Setup.ModelOf(Role.Reviewer), copy);
        copy.ReplaceFilesAndHistoryWith(
            written,
            isKept: inputs.Setup.Writer.IsLocal ? Takeover.IsRuleFile : InstructionFiles.Contain);
        return copy;
    }

    private static Workspace CommitChange(Handover handover, TemporaryFolder folder)
    {
        if (handover is not { Asked.Kind: ReviewKind.Fix, Past.Work: Workspace seen })
        {
            Workspace whole = handover.Work.Duplicate(folder);
            SkillCopy.Commit(whole, message: "The change to review");
            return whole;
        }

        Workspace copy = seen.Duplicate(folder);
        SkillCopy.Commit(copy, message: "The change as the last review saw it");
        copy.ReplaceWorkWith(handover.Work);
        SkillCopy.Commit(copy, message: "The fix to review");
        return copy;
    }

    private async Task<string> WriteCheckAsync(Ticket ticket, RunRecord record, Handover handover, Workspace copy)
    {
        if (KindsWithoutCheck.Contains(handover.Past.FindKindBehindFixes(handover.Asked)))
        {
            return "";
        }

        await record.KeepUnfinishedAsync(handover.Work);
        TimeSpan buildLimit = TimeSpan.FromMinutes(options.Limits.BuildMinutes);
        CheckGrade check = await _grader.CheckAsync(ticket, handover.Work, buildLimit);
        await File.WriteAllTextAsync(
            Path.Combine(copy.TempFolder, CheckFile),
            HandoffPrompts.WriteCheckResult(check));
        return $"../tmp/{CheckFile}";
    }

    private sealed record Handover(ReviewAsked Asked, Workspace Work, PastReview Past)
    {
        public ReviewAsked NameLastCommit(string range) =>
            Asked.Kind is ReviewKind.Spec or ReviewKind.Plan ? Asked : Asked with { Range = range };
    }

    private sealed record PastReview(ReviewKind Kind, string Findings, Workspace? Work)
    {
        public static readonly PastReview None =
            new PastReview(ReviewKind.Fix, HandoffPrompts.NoFindingsBefore, Work: null);

        public ReviewKind FindKindBehindFixes(ReviewAsked asked) => asked.Kind == ReviewKind.Fix ? Kind : asked.Kind;
    }
}
