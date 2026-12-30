using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class MockReviewResults
{
    public static ReviewResult Create(RepositoryFiles files, Ticket ticket, string caseName, string findings)
    {
        ReviewCase reviewCase = ReviewCases.Of(ticket).Single(found => found.Name == caseName);
        RunKey ticketKey = new RunKey(Ticket: RunKey.HashTicket(files, ticket), Shared: "shared");
        return new ReviewResult(
            Ticket: ticket.Name,
            Case: caseName,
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
