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
    public void Assert_the_skilled_writer_prompt_says_what_replaces_real_work()
    {
        string first = Write().Split('\n')[0];

        Assert.All(
            [
                "you are not the master session",
                "Nobody answers questions",
                "is the tracker entry and the spec",
                "write no spec, plan or notes file",
                "is waived here",
                "`../origin.git`, is all there is of GitHub",
                "clones go in the temporary folder, `../tmp`",
                "The finished work stays in this folder, committed or not",
            ],
            part => Assert.Contains(part, first, StringComparison.Ordinal));
    }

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
            ["Read", "Edit only", "Done when", "Stop and report if", "Leave to master", "Reviews", "Reply"],
            line => Assert.Contains($"\n{line}: ", brief, StringComparison.Ordinal));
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
                WriterBrief.Write(files, ticket, Skilled),
                StringComparison.Ordinal));
    }

    private string Write() => WriterBrief.Write(_repository.Files, _repository.ReadTicket(), Skilled);
}
