using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SharedReviewTest : IAsyncLifetime
{
    private const string PushMarker = "pushed";

    private SeenCall? _first;

    private SeenCall? _second;

    internal static readonly string[] Reviewers = [MockReviewTest.Haiku, "sonnet"];

    internal MockReviewTest Reviews { get; } = new MockReviewTest();

    internal SeenCall WithSkills => _first!;

    internal SeenCall WithoutSkills => _second!;

    internal IEnumerable<SeenReview> Seen => WithSkills.Seen.Concat(WithoutSkills.Seen);

    public bool HasPushed => File.Exists(Path.Combine(Reviews.Files.Root, PushMarker));

    public async ValueTask InitializeAsync()
    {
        WritePushHook();
        _first = await CallAsync();
        _second = await CallAsync();
    }

    public ValueTask DisposeAsync()
    {
        Reviews.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<SeenCall> CallAsync()
    {
        int builds = 0;
        MockBuildHost host = new MockBuildHost(_ => Task.FromResult<BuildRun>(
            new Ran(new Finished(ExitCode: 0, Output: $"build {++builds}.", Errors: ""))));
        List<SeenReview> seen = [];
        MockSessions sessions = MockReviewTest.Watching(request => seen.Add(SeenReview.Capture(request)));
        ReviewTestResult result = await Reviews.RunAsync(sessions, host, Reviewers);
        return new SeenCall(result, seen, builds);
    }

    private void WritePushHook()
    {
        string marker = Path.Combine(Reviews.Files.Root, PushMarker).Replace('\\', '/');
        TestFile.Write(
            path: Path.Combine(Reviews.Files.Root, ".githooks/pre-push"),
            text: $"#!/bin/sh\necho 'pre-push: refused, $*' >&2\necho ran > '{marker}'\n");
    }
}

internal sealed record SeenCall(ReviewTestResult Result, IReadOnlyList<SeenReview> Seen, int Builds);
