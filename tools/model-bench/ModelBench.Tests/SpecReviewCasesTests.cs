using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SpecReviewCasesTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void Assert_a_review_ticket_has_a_clean_and_two_planted_specs()
    {
        Ticket ticket = _repository.ReadTicket();
        MockPlantedSpecs.Write(ticket);

        IReadOnlyList<ReviewCase> cases = SpecReviewCases.Of(ticket);

        Assert.Equal(["clean", "planted-1", "planted-2"], cases.Select(one => one.Name));
        Assert.IsType<Planted.None>(cases[0].Defect);
        Assert.Empty(cases[0].Diffs);
        Assert.Equal([Path.Combine(ticket.Folder, "spec-planted-2.diff")], cases[2].Diffs);
        Assert.Equal(new Planted.Defect(MockPlantedSpecs.Defect), cases[1].Defect);
    }

    [Fact]
    public void Assert_a_ticket_without_planted_specs_has_no_spec_cases() =>
        Assert.Empty(SpecReviewCases.Of(_repository.AddPlantedChanges(MockRepository.TicketName)));
}
