using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Judging;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class HandoffLoop(RepositoryFiles files, RoleSessions sessions, RunOptions options)
{
    private const string CheckFile = "check.txt";

    private const string LastCommit = "HEAD~1..HEAD";

    private static readonly ReviewKind[] KindsWithoutCheck =
        [ReviewKind.Spec, ReviewKind.Plan, ReviewKind.Security];

    private readonly Grader _grader = new Grader(files, options.BuildHost) { Disk = options.Disk };

    public bool IsSpecTest { get; init; }

    public async Task<ReviewOutcome> RunAsync(ReviewInputs inputs)
    {
        Reviewed last = Reviewed.None with { Reply = inputs.FirstReply };
        PastReview past = PastReview.None;
        NextReview? next = NextReview.AskedBy(last.Reply);
        while (next is not null)
        {
            Handover handover = new Handover(next, inputs.Writer.HandOver().Copy, past);
            SessionOutcome review = await AskReviewerAsync(inputs, handover);
            if (review is not Completed { Text: string text })
            {
                return new Ended(last.Rounds, last.Verdict, review) { Reply = last.Reply };
            }

            last = new Reviewed(last.Rounds + 1, ReviewVerdicts.FindLast(text)) { Reply = last.Reply };
            if (string.IsNullOrWhiteSpace(text))
            {
                return last;
            }

            past = handover.Keep(findings: text, inputs.Record, isTakenOver: IsTakenOver(inputs));
            SessionOutcome written = await WriteOnAsync(inputs, next, past.Findings);
            last = last with { Reply = ReplyLine.ReadFrom(written, inputs.Setup.Method) };
            if (written is not Completed)
            {
                return new Ended(last.Rounds, last.Verdict, written) { Reply = last.Reply };
            }

            (next, past) = FindNextReview(inputs, last, past);
        }

        return last;
    }

    private static (NextReview? Next, PastReview Past) FindNextReview(
        ReviewInputs inputs,
        Reviewed last,
        PastReview past)
    {
        bool isFixLeftUnreviewed =
            past.Open.Length > 0
            && last.Reply is Ready or ReviewAsked { Kind: not ReviewKind.Fix }
            && !WorkflowFollowed.IsAtPassLimit(inputs.Record.ReadReviews(ReviewMethod.Handoff))
            && HasChangedSince(inputs, past.Work);
        if (!isFixLeftUnreviewed)
        {
            return (NextReview.AskedBy(last.Reply), past);
        }

        if (IsWordForWord(inputs, past))
        {
            inputs.Record.ConfirmFix();
            return (NextReview.AskedBy(last.Reply), past with { Open = [] });
        }

        NextReview demanded = new NextReview(past.Asked with { Kind = ReviewKind.Fix }, IsDemanded: true)
        {
            Dropped = (last.Reply as ReviewAsked)?.Kind,
        };
        return (demanded, past);
    }

    private static bool IsWordForWord(ReviewInputs inputs, PastReview past)
    {
        if (past.Work is not Workspace seen)
        {
            return false;
        }

        Workspace copy = seen.Duplicate(inputs.Record.CreateFolder("fix"));
        CommitFix(copy, inputs.Writer.HandOver().Copy);
        FixVerdict verdict = WordForWord.Check(
            (input, arguments) => Git.RunWithInput(copy.Root, copy.GitEnvironment, input, arguments),
            from: "HEAD~1",
            to: "HEAD",
            past.Open);
        return verdict is FixVerdict.Confirmed;
    }

    private static bool IsTakenOver(ReviewInputs inputs) =>
        inputs.Setup.Writer.IsLocal && !inputs.Setup.ModelOf(Role.Reviewer).IsLocal;

    private static bool HasChangedSince(ReviewInputs inputs, Workspace? asReviewed) =>
        asReviewed is not null
        && CopyFiles(inputs.Writer.HandOver().Copy, inputs.Record.CreateFolder("changed")).DiffFromStart()
            != asReviewed.DiffFromStart();

    private static Workspace CopyFiles(Workspace work, TemporaryFolder folder)
    {
        Workspace copy = work.CreateStartToCompareIn(folder);
        copy.ReplaceWorkWith(work);
        return copy;
    }

    private async Task<SessionOutcome> WriteOnAsync(ReviewInputs inputs, NextReview done, string findings)
    {
        RoleSession writer = await sessions.OpenAsync(
            RoleStart.OfWriter(inputs.Ticket, inputs.Setup, inputs.Writer.Workspace),
            inputs.Record);
        string prompt = HandoffPrompts.WriteNext(WriteBrief(inputs), done.Asked.Kind, findings);
        return await writer.AskAsync(
            done.Dropped is ReviewKind dropped ? prompt + HandoffPrompts.WriteDroppedReview(dropped) : prompt);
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
        bool isOneCommit = IsTakenOver(inputs) || handover.Next.IsDemanded;
        Workspace copy = isOneCommit
            ? CommitChange(handover, inputs.Setup.ModelOf(Role.Reviewer), folder)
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
            isOneCommit ? handover.NameLastCommit(LastCommit) : handover.Asked,
            new ReviewerExtras(PushOutput: checkFile, Findings: handover.Past.FindingsToCover)
            {
                TicketLine = NameTicketFor(inputs.Ticket, handover),
                Approval = IsSpecTest ? "" : WriterBrief.SpecApproved,
            }));
    }

    private string NameTicketFor(Ticket ticket, Handover handover) =>
        IsSpecTest && handover.Past.FindKindBehindFixes(handover.Asked) == ReviewKind.Spec
            ? $"{WriterBrief.NameTicketLine(ticket)}\n\n{WriterBrief.PlanLeftOut}"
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

    private static Workspace CommitChange(Handover handover, ModelChoice reviewer, TemporaryFolder folder)
    {
        if (handover is not { Asked.Kind: ReviewKind.Fix, Past.Work: Workspace seen })
        {
            Workspace whole = handover.Work.Duplicate(folder);
            SkillCopy.Commit(whole, message: "The change to review");
            return whole;
        }

        Workspace copy = seen.Duplicate(folder);
        SkillCopy.PointAtOriginFor(reviewer, copy);
        CommitFix(copy, handover.Work);
        return copy;
    }

    private static void CommitFix(Workspace copy, Workspace written)
    {
        SkillCopy.Commit(copy, message: "The change as the last review saw it");
        copy.ReplaceWorkWith(written);
        SkillCopy.Commit(copy, message: "The fix to review");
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

    private sealed record NextReview(ReviewAsked Asked, bool IsDemanded)
    {
        public ReviewKind? Dropped { get; init; }

        public static NextReview? AskedBy(Reply? reply) =>
            reply is ReviewAsked asked ? new NextReview(asked, IsDemanded: false) : null;
    }

    private sealed record Handover(NextReview Next, Workspace Work, PastReview Past)
    {
        public ReviewAsked Asked => Next.Asked;

        public PastReview Keep(string findings, RunRecord record, bool isTakenOver)
        {
            PastReview kept = Past.After(Asked, findings);
            return kept.Open.Length > 0 || isTakenOver
                ? kept with { Work = CopyFiles(Work, record.CreateFolder("reviewed")) }
                : kept;
        }

        public ReviewAsked NameLastCommit(string range) =>
            Asked.Kind is ReviewKind.Spec or ReviewKind.Plan ? Asked : Asked with { Range = range };
    }

    private sealed record PastReview(ReviewKind Kind, string Findings, Workspace? Work)
    {
        public static readonly PastReview None =
            new PastReview(ReviewKind.Fix, HandoffPrompts.NoFindingsBefore, Work: null);

        public ReviewAsked Asked { get; init; } = new ReviewAsked(ReviewKind.Fix, Spec: "", Range: "");

        public string[] Open { get; init; } = [];

        public string FindingsToCover => Open.Length > 0 ? string.Join("\n\n", Open) : Findings;

        public ReviewKind FindKindBehindFixes(ReviewAsked asked) => asked.Kind == ReviewKind.Fix ? Kind : asked.Kind;

        public PastReview After(ReviewAsked asked, string findings)
        {
            string found = ReviewPrompts.MakePathsRelative(findings).Trim();
            string[] uncovered = ReviewVerdicts.FindLast(findings) == ReviewVerdict.Clean ? [] : [found];
            bool isCheckedStillOpen =
                !KindsWithoutCheck.Contains(Kind) && Open.Length > 0 && asked.Kind == ReviewKind.Security;
            return new PastReview(isCheckedStillOpen ? Kind : FindKindBehindFixes(asked), found, Work: null)
            {
                Asked = asked,
                Open = asked.Kind == ReviewKind.Fix ? uncovered : [.. Open, .. uncovered],
            };
        }
    }
}
