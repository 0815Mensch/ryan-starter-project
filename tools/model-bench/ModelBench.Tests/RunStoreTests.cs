namespace ModelBench.Tests;

public sealed class RunStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("model-bench-test-").FullName;

    public void Dispose() => Folder.Delete(_folder);

    [Fact]
    public void Assert_a_stored_result_reads_back_unchanged()
    {
        var store = new RunStore(_folder);
        var key = new RunKey("2-1-bread", Setup.Parse("haiku"), Repeat: 2);
        var used = new Usage(Input: 1, Output: 2, CacheWrite: 3, CacheRead: 4, Cost: 0.25m);
        var usage = new Dictionary<string, Usage> { ["claude-haiku-5-5"] = used };
        var result = new RunResult(
            Ticket: "2-1-bread",
            Setup: "haiku@low",
            Fingerprint: "abc",
            Turns: 5,
            usage,
            new GradedRun(PassedHiddenTests: true, PassedCheck: false));

        store.Save(key, result);

        var read = store.Load(key) ?? throw new InvalidOperationException("Nothing was stored.");
        Assert.Equal(result with { Usage = read.Usage }, read);
        Assert.Equal(usage, read.Usage);
    }

    [Fact]
    public void Assert_a_run_without_a_result_is_not_finished() =>
        Assert.Null(new RunStore(_folder).Load(new RunKey("2-1-bread", Setup.Parse("haiku"), Repeat: 1)));
}
