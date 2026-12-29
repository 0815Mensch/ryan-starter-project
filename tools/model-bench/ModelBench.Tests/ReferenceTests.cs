using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ReferenceTests
{
    private const string Mended = MockReference.MendedLine;

    [Fact]
    public async Task Assert_a_clean_review_and_passing_hidden_tests_store_the_diff()
    {
        using MockReference reference = new MockReference();

        Accepted accepted = Assert.IsType<Accepted>(await reference.CreateAsync());

        Assert.Contains("+" + Mended, accepted.Diff, StringComparison.Ordinal);
        Assert.Equal(accepted.Diff, reference.ReadReference());
    }

    [Fact]
    public async Task Assert_the_solver_is_fable_at_high_effort_with_fable_reviewers()
    {
        using MockReference reference = new MockReference();

        await reference.CreateAsync();

        Assert.Equal([Role.Writer, Role.Reviewer], reference.Sessions.Requests.Select(call => call.Role));
        Assert.All(reference.Sessions.Requests, call => Assert.Equal(new ModelChoice("fable", "high"), call.Model));
    }

    [Fact]
    public async Task Assert_only_src_and_tests_are_stored()
    {
        using MockReference reference = new MockReference { ExtraFile = "notes/plan.md" };

        Accepted accepted = Assert.IsType<Accepted>(await reference.CreateAsync());

        Assert.DoesNotContain("notes/plan.md", accepted.Diff, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_change_that_needs_a_file_outside_src_and_tests_stores_nothing()
    {
        using MockReference reference = new MockReference
        {
            ExtraFile = "extra.txt",
            Host = MockReference.CheckFailingWithout("extra.txt"),
        };

        await reference.AssertRejectedAsync("outside src/ and tests/");
    }

    [Fact]
    public async Task Assert_four_unclean_reviews_store_nothing()
    {
        using MockReference reference = new MockReference { Review = MockReviewedRun.FindsFault };

        await reference.AssertRejectedAsync("review 4");

        Assert.Equal(4, reference.Sessions.Requests.Count(call => call.Role == Role.Reviewer));
    }

    [Fact]
    public async Task Assert_failing_hidden_tests_store_nothing()
    {
        using MockReference reference = new MockReference { Host = MockReference.Failing("dotnet") };

        await reference.AssertRejectedAsync(nameof(FailReason.HiddenTestsFailed));
    }

    [Fact]
    public async Task Assert_a_failing_check_stores_nothing()
    {
        using MockReference reference = new MockReference { Host = MockReference.Failing("sh") };

        await reference.AssertRejectedAsync(nameof(FailReason.CheckFailed));
    }

    [Fact]
    public async Task Assert_a_blocked_solver_stores_nothing()
    {
        using MockReference reference = new MockReference { Reply = "I changed it.\nBLOCKED a decision\n" };

        await reference.AssertRejectedAsync("BLOCKED a decision");
    }

    [Fact]
    public async Task Assert_the_solver_never_sees_the_hidden_tests()
    {
        using MockReference reference = new MockReference();

        await reference.CreateAsync();

        Assert.NotEmpty(reference.SeenFiles);
        string[] secrets = [MockRepository.HiddenFile, "reference.diff"];
        Assert.DoesNotContain(reference.SeenFiles, file => secrets.Contains(Path.GetFileName(file)));
        Assert.All(
            reference.Sessions.Requests,
            call => Assert.DoesNotContain("// hidden", call.Prompt, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_an_old_reference_is_removed_when_rejected()
    {
        using MockReference reference = new MockReference { Host = MockReference.Failing("dotnet") };
        Assert.True(File.Exists(reference.ReferenceFile), "The mock ticket starts with a reference.");

        await reference.CreateAsync();

        Assert.False(File.Exists(reference.ReferenceFile), "The old reference is gone.");
    }

    [Fact]
    public async Task Assert_an_interrupted_session_keeps_the_old_reference()
    {
        using MockReference reference = new MockReference { IsUsedUp = true };
        string old = reference.ReadReference();

        InvalidOperationException stop =
            await Assert.ThrowsAsync<InvalidOperationException>(reference.CreateAsync);

        Assert.Contains("Usage limit", stop.Message, StringComparison.Ordinal);
        Assert.Equal(old, reference.ReadReference());
    }

    [Fact]
    public async Task Assert_every_ticket_is_tried_and_a_rejected_one_is_named_for_a_person()
    {
        using MockReference reference = new MockReference { Host = MockReference.Failing("dotnet") };

        bool isDone = await reference.AreCreatedAsync();

        Assert.False(isDone, "A rejected ticket is not done.");
        Assert.Contains("a person has to look", reference.Log, StringComparison.Ordinal);
        Assert.Contains("references/runs-local/2-1-sample", reference.Log, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_reference_is_refused_with_bubblewrap()
    {
        using MockRepository repository = MockRepository.Create("\n");

        FormatException refusal = Assert.Throws<FormatException>(
            () => CommandLine.Parse(["--reference", "--builds", "bwrap"], repository.Files));

        Assert.Contains("--builds bwrap refuses", refusal.Message, StringComparison.Ordinal);
    }
}
