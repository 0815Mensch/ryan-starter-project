using System.IO.Compression;
using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ResultPackTests : IDisposable
{
    private static readonly string[] Packed =
    [
        "finals.md",
        "report.md",
        "reviews-bwrap/t/c/haiku@low/1/result.json",
        "reviews-local/t/c/haiku@low/1/result.json",
        "reviews/t/c/haiku@low/1/result.json",
        "runs-bwrap/t/haiku@low/1/change.diff",
        "runs-bwrap/t/haiku@low/1/result.json",
        "runs-local/t/haiku@low/1/result.json",
        "runs/t/haiku@low/1/change.diff",
        "runs/t/haiku@low/1/result.json",
        "scores/spec-test/t/hash-1.json",
        "scores/t/hash-1.json",
        "screen.md",
        "spec-reviews-bwrap/t/c/haiku@low/1/result.json",
        "spec-reviews-local/t/c/haiku@low/1/result.json",
        "spec-reviews/t/c/haiku@low/1/result.json",
        "spec-runs-bwrap/t/haiku@low/1/result.json",
        "spec-runs-local/t/haiku@low/1/result.json",
        "spec-runs/t/haiku@low/1/result.json",
        "spec-runs/t/haiku@low/1/spec.md",
    ];

    private static readonly string[] LeftOut =
    [
        "runs/t/haiku@low/1/transcript-1.jsonl",
        "runs/t/haiku@low/1/requests.log",
        "runs/t/haiku@low/1/check.log",
        "runs/t/haiku@low/1.work-folders",
        "runs/t/haiku@low/2/unfinished/change.diff",
        "runs/t/haiku@low/2/unfinished/transcript-1.jsonl",
        "guard-holes/runs/t/haiku@low/3/result.json",
        "rehearsal/runs/t/haiku@low/1/result.json",
        "reference/runs/t/fable@high/1/result.json",
        "winner-skills.txt",
    ];

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    private string Zip => Path.Combine(ResultsFolder, ResultPack.FileName);

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_the_zip_holds_results_changes_specs_scores_and_reports()
    {
        Store([.. Packed, .. LeftOut]);

        ExitCode exitCode = await PackAsync();

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(Packed, ListZip());
        Assert.Contains($"Packed {Packed.Length} files into {Zip}", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_second_pack_replaces_the_first()
    {
        Store(["runs/t/haiku@low/1/result.json", "report.md"]);
        await PackAsync();
        File.Delete(Path.Combine(ResultsFolder, "report.md"));

        await PackAsync();

        Assert.Equal(["runs/t/haiku@low/1/result.json"], ListZip());
    }

    [Fact]
    public async Task Assert_pack_without_results_says_so_and_writes_nothing()
    {
        ExitCode exitCode = await PackAsync();

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Contains("Nothing to pack", _output.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(Zip));
    }

    [Theory]
    [InlineData("haiku@low+skills", "--pack takes no setup")]
    [InlineData("--report", "cannot be used together")]
    [InlineData("--ticket", "--pack takes no --ticket")]
    public async Task Assert_pack_takes_no_setup_and_no_other_task(string argument, string refusal)
    {
        string[] more = argument == "--ticket" ? [argument, MockRepository.TicketName] : [argument];

        ExitCode exitCode = await PackAsync(more);

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(refusal, _output.ToString(), StringComparison.Ordinal);
    }

    private Task<ExitCode> PackAsync(params string[] more)
    {
        MockSessions sessions = new MockSessions(_ => MockSessions.Finish(""));
        return MockCommandLine.Create(sessions, _output).RunAsync(["--pack", .. more], _repository.Files.Root);
    }

    private void Store(IEnumerable<string> files)
    {
        foreach (string file in files)
        {
            string path = Path.Combine(ResultsFolder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "");
            File.WriteAllText(path, file);
        }
    }

    private IReadOnlyList<string> ListZip()
    {
        using ZipArchive zip = ZipFile.OpenRead(Zip);
        return [.. zip.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal)];
    }
}
