using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Running;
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

        Accepted accepted = Assert.IsType<Accepted>(await reference.CreateOrDeleteAsync());

        Assert.Contains("+" + Mended, accepted.Diff, StringComparison.Ordinal);
        Assert.Equal(accepted.Diff, reference.ReadReference());
    }

    [Fact]
    public async Task Assert_an_accepted_reference_stores_the_finalized_spec_of_its_solving_run()
    {
        using MockReference reference = new MockReference();

        Accepted accepted = Assert.IsType<Accepted>(await reference.CreateOrDeleteAsync());

        Assert.Equal(MockReference.FinalizedSpec, accepted.FinalSpec);
        Assert.Equal(
            MockReference.FinalizedSpec,
            await File.ReadAllTextAsync(reference.FinalSpecFile, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("", "is not finalized")]
    [InlineData("# Late fee\n\n## Description\nx\n\n## Scope\ny\n\n## Acceptance criteria\n", "## Scope")]
    public async Task Assert_a_solving_run_that_leaves_the_spec_unfinalized_stores_no_reference(
        string written,
        string why)
    {
        using MockReference reference = new MockReference { WrittenSpec = written };

        await reference.AssertRejectedAsync(why);
    }

    [Fact]
    public async Task Assert_a_finalized_spec_that_loses_a_criterion_stores_no_reference()
    {
        using MockReference reference = new MockReference();
        await File.WriteAllTextAsync(
            reference.ApprovedSpecFile,
            $"# Late fee\n\n## Acceptance criteria\n{MockRepository.Criterion}\n",
            TestContext.Current.CancellationToken);

        await reference.AssertRejectedAsync("criterion");
    }

    [Fact]
    public async Task Assert_an_untouched_approved_spec_of_only_the_final_sections_stores_no_reference()
    {
        using MockReference reference = new MockReference { WrittenSpec = "" };
        await File.WriteAllTextAsync(
            reference.ApprovedSpecFile,
            "# Late fee\n\n## Description\nApproved.\n\n## Acceptance criteria\n",
            TestContext.Current.CancellationToken);

        await reference.AssertRejectedAsync("it is the approved text");
    }

    [Fact]
    public async Task Assert_a_link_in_place_of_the_spec_is_not_followed()
    {
        using TemporaryFolder outside = TemporaryFolder.Create("outside");
        string target = Path.Combine(outside.Path, "outside.md");
        await File.WriteAllTextAsync(target, MockReference.FinalizedSpec, TestContext.Current.CancellationToken);
        using MockReference reference = new MockReference { WrittenSpec = "" };
        reference.Alter = (request, session) =>
        {
            if (request.Role == Role.Writer)
            {
                string spec = Path.Combine(request.Folder, Ticket.LocateSpecInCopy(MockRepository.TicketName));
                File.Delete(spec);
                LinkOrSkip.CreateFileLink(spec, target);
            }

            return session;
        };

        // Git for Windows may write the link as a text file that holds its path, which is rejected for another reason.
        await reference.AssertRejectedAsync(OperatingSystem.IsWindows() ? "cannot be stored: " : "no plain file");
    }

    [Fact]
    public async Task Assert_the_solving_session_never_gets_the_stored_finalized_spec()
    {
        using MockReference reference = new MockReference();
        List<string> seen = [];
        reference.Alter = (request, session) =>
        {
            seen.Add(SessionSight.ReadAll(request));
            return session;
        };

        await reference.CreateOrDeleteAsync();

        Assert.NotEmpty(seen);
        Assert.All(seen, sight => Assert.DoesNotContain(
            MockRepository.FinalSpecMark,
            sight,
            StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_the_solver_is_fable_at_high_effort_with_fable_reviewers()
    {
        using MockReference reference = new MockReference();

        await reference.CreateOrDeleteAsync();

        Assert.Equal([Role.Writer, Role.Reviewer], reference.Sessions.Requests.Select(call => call.Role));
        Assert.All(reference.Sessions.Requests, call => Assert.Equal(new ModelChoice("fable", "high"), call.Model));
    }

    [Fact]
    public async Task Assert_a_stored_solving_run_is_judged_again_without_a_new_session()
    {
        using MockReference reference = new MockReference();
        Accepted first = Assert.IsType<Accepted>(await reference.CreateOrDeleteAsync());
        int sessions = reference.Sessions.Requests.Count;
        File.Delete(reference.ReferenceFile);

        Assert.IsType<Accepted>(await reference.CreateOrDeleteAsync());

        Assert.Equal(sessions, reference.Sessions.Requests.Count);
        Assert.Equal(first.Diff, reference.ReadReference());
    }

    [Theory]
    [InlineData("BLOCKED a decision", MockReviewedRun.FindsNothing, "BLOCKED a decision")]
    [InlineData("Done.", MockReviewedRun.FindsFault, "review 4")]
    public async Task Assert_a_stored_rejection_stays_without_a_new_session(string reply, string review, string why)
    {
        using MockReference reference = new MockReference { Reply = reply, Review = review };
        await reference.AssertRejectedAsync(why);
        int sessions = reference.Sessions.Requests.Count;

        await reference.AssertRejectedAsync(why);

        Assert.Equal(sessions, reference.Sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_a_stored_failed_result_stays_without_a_new_session()
    {
        using MockReference reference = new MockReference { Host = MockReference.Failing("dotnet") };
        await reference.AssertRejectedAsync(nameof(FailReason.HiddenTestsFailed));
        int sessions = reference.Sessions.Requests.Count;

        await reference.AssertRejectedAsync(nameof(FailReason.HiddenTestsFailed));

        Assert.Equal(sessions, reference.Sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_a_changed_review_prompt_solves_the_reference_again()
    {
        using MockReference reference = new MockReference();
        await reference.CreateOrDeleteAsync();
        int sessions = reference.Sessions.Requests.Count;
        reference.ChangeReviewPrompt();

        await reference.CreateOrDeleteAsync();

        Assert.Equal(2 * sessions, reference.Sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_only_src_and_tests_are_stored()
    {
        using MockReference reference = new MockReference { ExtraFile = "notes/plan.md" };

        Accepted accepted = Assert.IsType<Accepted>(await reference.CreateOrDeleteAsync());

        Assert.DoesNotContain("notes/plan.md", accepted.Diff, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_reference_session_gets_the_full_brief_and_stores_only_src_and_tests()
    {
        using MockReference reference = new MockReference { ExtraFile = "specs/late-fee/spec.md" };

        Accepted accepted = Assert.IsType<Accepted>(await reference.CreateOrDeleteAsync());

        SessionRequest solving = reference.Sessions.Requests[0];
        Assert.Equal(SkillSet.Full, solving.Skills);
        Assert.Contains("plan, code, every review and finalize included", solving.Prompt, StringComparison.Ordinal);
        Assert.Contains("Reviews: fable, high, for every review", solving.Prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("specs/", accepted.Diff, StringComparison.Ordinal);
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
    public async Task Assert_a_blocked_solver_gets_no_review_and_its_transcript_is_kept()
    {
        using MockReference reference = new MockReference { Reply = "BLOCKED a decision" };

        await reference.CreateOrDeleteAsync();

        Assert.Equal([Role.Writer], reference.Sessions.Requests.Select(call => call.Role));
        Assert.Single(reference.FindTranscripts());
    }

    [Fact]
    public async Task Assert_a_solver_blocked_in_a_fix_round_is_reviewed_no_more()
    {
        using MockReference reference = new MockReference
        {
            Review = MockReviewedRun.FindsFault,
            FixReply = "BLOCKED a decision",
        };

        await reference.AssertRejectedAsync("BLOCKED a decision");

        Assert.Equal(
            [Role.Writer, Role.Reviewer, Role.Writer],
            reference.Sessions.Requests.Select(call => call.Role));
        Assert.Equal(3, reference.FindTranscripts().Count);
    }

    [Fact]
    public async Task Assert_the_solver_never_sees_the_hidden_tests()
    {
        using MockReference reference = new MockReference();

        await reference.CreateOrDeleteAsync();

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

        await reference.CreateOrDeleteAsync();

        Assert.False(File.Exists(reference.ReferenceFile), "The old reference is gone.");
    }

    [Fact]
    public async Task Assert_a_broken_session_keeps_the_old_reference()
    {
        using MockReference reference = new MockReference { IsBroken = true };
        string old = reference.ReadReference();

        await Assert.ThrowsAsync<InvalidOperationException>(reference.CreateOrDeleteAsync);

        Assert.Equal(old, reference.ReadReference());
    }

    [Fact]
    public async Task Assert_a_usage_limit_is_waited_out_and_the_ticket_solved_again()
    {
        using MockReference reference = new MockReference { UsedUpCalls = 1 };

        Accepted accepted = Assert.IsType<Accepted>(await reference.CreateOrDeleteAsync());

        Assert.Equal(accepted.Diff, reference.ReadReference());
        Assert.Contains("Waiting, resumes at", reference.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_every_ticket_is_tried_and_a_rejected_one_is_named_for_a_person()
    {
        using MockReference reference = new MockReference { Host = MockReference.Failing("dotnet") };

        bool isDone = await reference.CreateOrDeleteAllAsync();

        Assert.False(isDone, "A rejected ticket is not done.");
        Assert.Contains("a person has to look", reference.Log, StringComparison.Ordinal);
        Assert.Contains("references/runs-local/2-1-sample", reference.Log, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_reference_is_allowed_with_bwrap()
    {
        using MockRepository repository = MockRepository.Create("\n");

        RunCommand command = CommandLine.Parse(["--reference", "--builds", "bwrap"], repository.Files);

        Assert.Equal((BenchTask.Reference, BuildPlace.Bubblewrap), (command.Task, command.Builds));
    }
}
