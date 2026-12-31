using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class SpecReview(RepositoryFiles files, RoleSessions sessions)
{
    private const string LeftOutNote = "The spec leaves out Design, Slices and Plan on purpose.";

    public static string WritePrompt(string ticketName)
    {
        string handoff = HandoffPrompts.WriteReview(
            new ReviewAsked(ReviewKind.Spec, Spec: Ticket.LocateSpecInCopy(ticketName), Range: ""),
            new ReviewerExtras(PushOutput: "", Findings: ""));
        string ticketLine = $"The spec was written from the ticket in {LocateTicket(ticketName)}.";
        return string.Join("\n\n", handoff, ticketLine, LeftOutNote);
    }

    public static RunKey CreateKey(RunKey setupKey, ReviewCase reviewCase) =>
        RunKey.ForPrompt(RunKey.ForCase(setupKey, reviewCase), WritePrompt(ticketName: "<KEY>"));

    public async Task<ReviewOutcome> RunAsync(Ticket ticket, ReviewCase reviewCase, Setup setup, RunRecord record)
    {
        Workspace copy = Workspace.Create(files, ticket, record.CreateFolder("review"), setup.NeededCopy);
        CommitCase(copy, ticket, reviewCase);
        ReviewerTask task = new ReviewerTask(ticket, setup, copy, WritePrompt(ticket.Name));
        return await ChainReview.AskFreshReviewerAsync(sessions, record, task);
    }

    private static string LocateTicket(string ticketName) => $"specs/{ticketName}/ticket.md";

    private static void CommitCase(Workspace copy, Ticket ticket, ReviewCase reviewCase)
    {
        ChainReview.WriteInCopy(copy, LocateTicket(ticket.Name), ticket.Text.ReplaceLineEndings("\n"));
        ChainReview.WriteInCopy(copy, Ticket.LocateSpecInCopy(ticket.Name), ticket.SpecText);
        reviewCase.ApplyTo(copy);

        // One message for every case, so that the history does not tell them apart.
        SkillCopy.Commit(copy, message: "The spec to review");

        Git.Run(copy.Root, copy.GitEnvironment, "push", "--quiet", "--no-verify", "origin", "HEAD");
    }
}
