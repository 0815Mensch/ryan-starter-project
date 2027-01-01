using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class MockReviewResults
{
    public static ReviewResult Create(RepositoryFiles files, Ticket ticket, string caseName, string findings) =>
        Create(files, ticket, ReviewCases.Of(ticket).Single(found => found.Name == caseName), findings);

    public static ReviewResult CreateOfSpec(
        RepositoryFiles files,
        Ticket ticket,
        string caseName,
        string findings)
    {
        ReviewCase reviewCase = SpecReviewCases.Of(ticket).Single(found => found.Name == caseName);
        return Create(files, ticket, reviewCase, findings) with { IsOfSpec = true };
    }

    private static ReviewResult Create(
        RepositoryFiles files,
        Ticket ticket,
        ReviewCase reviewCase,
        string findings)
    {
        RunKey ticketKey = new RunKey(Ticket: RunKey.HashTicket(files, ticket), Shared: "shared");
        return new ReviewResult(
            Ticket: ticket.Name,
            Case: reviewCase.Name,
            Setup: "haiku@low",
            Repeat: 1,
            Key: RunKey.ForCase(ticketKey, reviewCase),
            Verdict: ReviewVerdict.NotClean,
            Findings: findings,
            Reason: FailReason.None,
            Usage: [],
            ServerRequests: 0,
            Versions: [],
            Place: BuildPlace.Sandbox);
    }
}
