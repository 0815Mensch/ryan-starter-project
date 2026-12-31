using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class WriterBriefTests : IDisposable
{
    private static readonly Setup Skilled = Setup.Parse("haiku+skills");

    private readonly MockRepository _repository = MockRepository.Create("\n");

    public WriterBriefTests()
    {
        MockSkills.WriteBrief(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
    }

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void Assert_the_skilled_brief_fills_every_line_from_the_ticket()
    {
        string brief = Write();

        Assert.Contains($"Goal: do the ticket `{MockRepository.TicketName}`.", brief, StringComparison.Ordinal);
        Assert.Contains($"\n\n{MockSkills.Story}\n\n", brief, StringComparison.Ordinal);
        Assert.Contains($"In scope:\n\n{MockSkills.InScope}\n\n", brief, StringComparison.Ordinal);
        Assert.Contains($"Out of scope:\n\n{MockSkills.OutOfScope}\n\n", brief, StringComparison.Ordinal);
        Assert.Contains($"\n\n{MockSkills.Criteria}\n\n", brief, StringComparison.Ordinal);
        Assert.Contains($"Commit: `\"{MockRepository.TicketName}: <summary>\"`", brief, StringComparison.Ordinal);
        Assert.All(
            ["Read", "Edit only", "Done when", "Leave to master"],
            line => Assert.Contains($"\n{line}: ", brief, StringComparison.Ordinal));
        Assert.Contains("\nReviews: haiku, low, for every review", brief, StringComparison.Ordinal);
        Assert.DoesNotMatch("<[A-Z ]+>", brief);
    }

    [Fact]
    public void Assert_a_ticket_with_windows_line_ends_fills_the_same_brief()
    {
        string expected = Write();
        Ticket ticket = _repository.ReadTicket();
        string file = Path.Combine(ticket.Folder, "ticket.md");
        File.WriteAllText(file, ticket.Text.ReplaceLineEndings("\r\n"));

        Assert.Equal(expected, Write());
    }

    [Fact]
    public void Assert_a_ticket_without_a_section_stops()
    {
        Ticket ticket = _repository.ReadTicket();
        string text = ticket.Text.Replace("## In scope", "## Scope", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(ticket.Folder, "ticket.md"), text);

        InvalidOperationException stop = Assert.Throws<InvalidOperationException>(Write);

        Assert.Contains("In scope", stop.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_every_real_ticket_fills_the_brief()
    {
        RepositoryFiles files = new RepositoryFiles(Fixture.Locate("../../../.."));

        Assert.All(
            Ticket.ReadAll(files.BenchFolder),
            ticket => Assert.Contains(
                ticket.Name,
                WriterBrief.Write(files, ticket, Skilled, BuildPlace.Sandbox),
                StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_the_prompt_without_skills_holds_the_ticket_and_then_the_spec()
    {
        MockWriterPrompt.Write(_repository.Files);
        Ticket ticket = _repository.ReadTicket();

        string prompt = WriterBrief.Write(_repository.Files, ticket, Setup.Parse("haiku"), BuildPlace.Sandbox);

        Assert.Equal(
            $"{MockWriterPrompt.Text}\n\n{ticket.Text.TrimEnd()}\n\n{MockRepository.SpecText}\n",
            prompt);
    }

    private string Write() =>
        WriterBrief.Write(_repository.Files, _repository.ReadTicket(), Skilled, BuildPlace.Sandbox);
}
