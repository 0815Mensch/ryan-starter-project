using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class SpecRunTests
{
    [Fact]
    public async Task Assert_the_spec_brief_asks_for_a_spec_and_no_code()
    {
        await RunToResultAsync();

        string prompt = Assert.Single(_requests).Prompt;
        Assert.All(
            [
                $"Goal: write the spec of the ticket `{Ticket.Name}` to `{SpecName}`.",
                "Do only the spec phase of the skills, the spec and its review: no plan, no code and no later phase",
                MockSkills.Story,
                MockSkills.InScope,
                MockSkills.OutOfScope,
                MockSkills.Criteria,
                "\nEdit only: `specs/`\n",
                "\nCheck: none: no code is written.\n",
                $"`The spec was written from the ticket in {TicketName}.`",
            ],
            part => Assert.Contains(part, prompt, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_the_spec_brief_names_no_approved_spec()
    {
        await RunToResultAsync();

        string prompt = Assert.Single(_requests).Prompt;
        Assert.DoesNotContain("approved", prompt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(MockRepository.SpecText, prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_new_approved_spec_outdates_no_spec_run()
    {
        RunKey before = await CreateKeyAsync();

        await File.AppendAllTextAsync(Ticket.SpecFile, "One more criterion.\n", TestContext.Current.CancellationToken);
        await File.AppendAllTextAsync(
            Path.Combine(Ticket.HiddenFolder, MockRepository.HiddenFile), "// more\n",
            TestContext.Current.CancellationToken);
        await File.AppendAllTextAsync(Ticket.ReferenceDiff, "\n", TestContext.Current.CancellationToken);

        Assert.Equal(before, await CreateKeyAsync());
    }

    [Theory]
    [InlineData("tools/model-bench/spec-writer.md")]
    [InlineData($"tools/model-bench/tickets/{MockRepository.TicketName}/ticket.md")]
    public async Task Assert_a_changed_brief_or_ticket_outdates_a_spec_run(string file)
    {
        RunKey before = await CreateKeyAsync();

        await File.AppendAllTextAsync(
            Path.Combine(_repository.Files.Root, file), "One more line.\n",
            TestContext.Current.CancellationToken);

        Assert.NotEqual(before, await CreateKeyAsync());
    }
}
