using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SharedReviewTest : IAsyncLifetime
{
    private const string PushMarker = "pushed";

    private readonly MockReviewTest _reviews = new MockReviewTest();

    private readonly List<SeenReview> _seen = [];

    internal static readonly string[] Reviewers = [MockReviewTest.Haiku, "sonnet"];

    internal MockReviewTest Reviews => _reviews;

    internal IReadOnlyList<SeenReview> Seen => _seen;

    internal IEnumerable<SeenReview> SeenWithSkills => _seen.Where(seen => seen.HasSkills);

    internal IEnumerable<SeenReview> SeenWithoutSkills => _seen.Where(seen => !seen.HasSkills);

    public int Builds { get; private set; }

    public bool HasPushed => File.Exists(Path.Combine(_reviews.Files.Root, PushMarker));

    internal ReviewTestResult? Result { get; private set; }

    public async ValueTask InitializeAsync()
    {
        WritePushHook();
        MockBuildHost host = new MockBuildHost(_ => Task.FromResult<BuildRun>(Build()));
        MockSessions sessions = MockReviewTest.Watching(request => _seen.Add(SeenReview.Capture(request)));

        Result = await _reviews.RunAsync(sessions, host, Reviewers);
    }

    public ValueTask DisposeAsync()
    {
        _reviews.Dispose();
        return ValueTask.CompletedTask;
    }

    private void WritePushHook()
    {
        string marker = Path.Combine(_reviews.Files.Root, PushMarker).Replace('\\', '/');
        TestFile.Write(
            path: Path.Combine(_reviews.Files.Root, ".githooks/pre-push"),
            text: $"#!/bin/sh\necho 'pre-push: refused, $*' >&2\necho ran > '{marker}'\n");
    }

    private Ran Build()
    {
        Builds++;
        return new Ran(new Finished(ExitCode: 0, Output: $"build {Builds}.", Errors: ""));
    }
}
