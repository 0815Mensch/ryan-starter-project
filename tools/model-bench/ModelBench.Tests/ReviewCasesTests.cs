using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ReviewCasesTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void Assert_a_ticket_with_planted_changes_has_a_clean_and_two_planted_cases()
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);

        IReadOnlyList<ReviewCase> cases = ReviewCases.Of(ticket);

        Assert.Equal(["clean", "planted-1", "planted-2"], cases.Select(one => one.Name));
        Assert.IsType<Planted.None>(cases[0].Defect);
        Assert.Equal([ticket.ReferenceDiff], cases[0].Diffs);
        Assert.Equal([ticket.ReferenceDiff, Path.Combine(ticket.Folder, "planted-2.diff")], cases[2].Diffs);
        Assert.Equal(new Planted.Defect(MockRepository.PlantedLine), cases[1].Defect);
    }

    [Fact]
    public void Assert_a_ticket_without_planted_changes_has_no_case() =>
        Assert.Empty(ReviewCases.Of(_repository.ReadTicket()));
}
