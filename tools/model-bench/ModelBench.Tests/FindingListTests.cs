using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class FindingListTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly Ticket _ticket;

    public FindingListTests() => _ticket = _repository.AddPlantedChanges(MockRepository.TicketName);

    public void Dispose() => _repository.Dispose();

    [Theory]
    [InlineData(ReviewVerdict.Clean, "The fee is fine.")]
    [InlineData(ReviewVerdict.NotClean, " \n")]
    [InlineData(ReviewVerdict.Unreadable, "")]
    [InlineData(ReviewVerdict.None, "The fee is wrong.")]
    public void Assert_a_clean_empty_or_failed_review_has_no_finding(ReviewVerdict verdict, string reply) =>
        Assert.Empty(JudgedReview.ListFindings(Create(verdict, reply)));

    [Fact]
    public void Assert_a_reply_with_only_a_minor_finding_parsed_is_not_judged_whole()
    {
        ReviewResult review = Create(ReviewVerdict.NotClean, "- Minor: a short name\nThe fee is wrong.");

        Assert.Empty(JudgedReview.ListFindings(review));
    }

    [Fact]
    public void Assert_a_finding_parsed_in_an_unreadable_review_is_listed()
    {
        ReviewResult review = Create(ReviewVerdict.Unreadable, "- Important: a.cs:3: the fee is wrong");

        Assert.Equal(["a.cs:3: the fee is wrong"], JudgedReview.ListFindings(review));
    }

    [Fact]
    public void Assert_the_minor_findings_under_a_heading_are_listed()
    {
        ReviewResult review = Create(ReviewVerdict.Clean, "### Minor\n- a short name\n- none");

        Assert.Equal(["a short name"], JudgedReview.ListMinorFindings(review));
    }

    private ReviewResult Create(ReviewVerdict verdict, string reply) =>
        MockReviewResults.Create(_repository.Files, _ticket, "clean", reply) with { Verdict = verdict };
}
