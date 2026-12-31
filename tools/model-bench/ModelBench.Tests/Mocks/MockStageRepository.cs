using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Tests.Mocks;

internal static class MockStageRepository
{
    public static MockRepository Create()
    {
        MockRepository repository = MockRepository.Create("\n");
        MockWriterPrompt.Write(repository.Files);
        MockReviewPrompt.Write(repository.Files);
        MockSkills.Write(repository.Files);
        foreach (string ticket in ScreenTickets.Names.Union(ReviewTickets.Names, StringComparer.Ordinal))
        {
            repository.AddTicket(ticket);
        }

        foreach (Ticket ticket in Ticket.ReadAll(repository.Files.BenchFolder))
        {
            MockSkills.WriteStory(ticket);
        }

        return repository;
    }
}
