using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class ReviewLoop(RepositoryFiles files, RoleSessions sessions, RunOptions options)
{
    public const int UsualMaxReviews = 5;

    public const int ReferenceMaxReviews = 4;

    private readonly Grader _grader = new Grader(files, options.BuildHost) { Disk = options.Disk };

    public Task<ReviewOutcome> RunAsync(ReviewInputs inputs) => RunAsync(inputs, ReviewAsync);

    public async Task<ReviewOutcome> RunAsync(
        ReviewInputs inputs,
        Func<ReviewInputs, Task<SessionOutcome>> askReviewerAsync)
    {
        Reviewed last = Reviewed.None with { Reply = inputs.FirstReply };
        while (true)
        {
            SessionOutcome review = await askReviewerAsync(inputs);
            if (review is not Completed { Text: string findings })
            {
                return new Ended(last.Rounds, last.Verdict, review) { Reply = last.Reply };
            }

            last = new Reviewed(last.Rounds + 1, ReviewVerdicts.FindLast(findings)) { Reply = last.Reply };
            AfterReview next = ChooseAfter(inputs, last, findings);
            if (next == AfterReview.Stop)
            {
                return last;
            }

            ReviewOutcome fixedUp = await FixAsync(inputs, last, findings);
            if (fixedUp is not Reviewed done || next == AfterReview.FixAndStop || done.Reply is Blocked)
            {
                return fixedUp;
            }

            last = done;
        }
    }

    private static AfterReview ChooseAfter(ReviewInputs inputs, Reviewed last, string findings)
    {
        if (inputs.IsReviewOnly)
        {
            return AfterReview.Stop;
        }

        return last.Verdict switch
        {
            ReviewVerdict.NotClean when last.Rounds < inputs.MaxReviews => AfterReview.FixAndReview,
            ReviewVerdict.Clean when ReviewFindings.HasMinorOrUnread(findings) => AfterReview.FixAndStop,
            _ => AfterReview.Stop,
        };
    }

    private async Task<ReviewOutcome> FixAsync(ReviewInputs inputs, Reviewed last, string findings)
    {
        SessionOutcome fix = await inputs.Writer.AskAsync(
            WriterBrief.WriteFix(files, inputs.Setup, last.Verdict, findings));
        Reply? reply = inputs.Setup.UsesSkills ? ReplyLine.ReadFrom(fix, inputs.Setup.Method) : null;
        return fix is Completed
            ? last with { Reply = reply }
            : new Ended(last.Rounds, last.Verdict, fix) { Reply = reply };
    }

    private async Task<SessionOutcome> ReviewAsync(ReviewInputs inputs)
    {
        Workspace work = inputs.Writer.HandOver().Copy;
        string diff = await inputs.Record.KeepUnfinishedAsync(work);
        TimeSpan buildLimit = TimeSpan.FromMinutes(options.Limits.BuildMinutes);
        CheckGrade check = await _grader.CheckAsync(inputs.Ticket, work, buildLimit);
        Workspace copy = work.Duplicate(inputs.Record.CreateFolder("review"));
        SkillCopy.PointAtOriginFor(inputs.Setup.ModelOf(Role.Reviewer), copy);
        RoleStart start = new RoleStart(
            inputs.Ticket,
            Role.Reviewer,
            inputs.Setup,
            copy,
            CanBuild: !inputs.Setup.Writer.IsLocal);
        RoleSession reviewer = await sessions.OpenAsync(start, inputs.Record);
        return await reviewer.AskAsync(
            ReviewPrompts.WriteReview(files, inputs.Ticket, check, diff));
    }
}

public sealed record ReviewInputs(Ticket Ticket, Setup Setup, RoleSession Writer, int MaxReviews, RunRecord Record)
{
    public Reply? FirstReply { get; init; }

    public bool IsReviewOnly { get; init; }
}

public abstract record ReviewOutcome(int Rounds, ReviewVerdict Verdict)
{
    public Reply? Reply { get; init; }
}

public sealed record Reviewed(int Rounds, ReviewVerdict Verdict) : ReviewOutcome(Rounds, Verdict)
{
    public static readonly Reviewed None = new Reviewed(Rounds: 0, ReviewVerdict.None);
}

public sealed record Ended(int Rounds, ReviewVerdict Verdict, SessionOutcome Why) : ReviewOutcome(Rounds, Verdict);

internal enum AfterReview
{
    Stop,
    FixAndReview,
    FixAndStop,
}
