using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class CleanFindingChecksTests
{
    [Fact]
    public async Task Assert_the_judge_of_a_finding_on_a_spec_gets_the_ticket_spec_left_out_line_and_rules()
    {
        MockPlantedSpecs.Write(_ticket);
        ReviewResult review = MockReviewResults.CreateOfSpec(_repository.Files, _ticket, Clean, Finding) with
        {
            JudgedBy = "Severity words of the spec review.",
        };
        ReviewStore.OfSpecReviews(ResultsFolder).Save(review);

        await CheckAsync();

        string prompt = Assert.Single(_sessions.Requests).Prompt;
        Assert.All(
            [
                _ticket.Text.TrimEnd(),
                _ticket.SpecText.TrimEnd(),
                "<left-out>\nThe spec leaves out Design, Slices and Plan on purpose.\n</left-out>",
                "Severity words of the spec review.",
                "1. src/Toolshed/Fee.cs:3: the fee is a cent high",
            ],
            part => Assert.Contains(part, prompt, StringComparison.Ordinal));
        Assert.DoesNotContain("diff --git ", prompt, StringComparison.Ordinal);
        Assert.False(Judge(review).IsUnjudged);
    }
}
