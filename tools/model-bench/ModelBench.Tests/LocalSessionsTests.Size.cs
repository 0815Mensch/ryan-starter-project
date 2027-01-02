using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class LocalSessionsTests
{
    private const long AboveTheLimit = WorkSize.MaxBytes + 1;

    [Theory]
    [InlineData("src/Toolshed/large.bin")]
    [InlineData(".git/objects/large.pack")]
    [InlineData("../origin.git/objects/large.pack")]
    public async Task Assert_work_above_the_size_limit_is_stored_as_failed_and_not_read(string file)
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = call =>
        {
            WriteEmptySpace(Path.Combine(call.Command.Folder, file), AboveTheLimit);
            return call.AnswerAsync("Done.");
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.SizeLimit, result.Reason);
        Assert.Empty(run.ReadRunFile(ResultStore.ChangeFile));
    }

    [Fact]
    public async Task Assert_work_of_too_many_files_and_folders_is_stored_as_failed()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = call =>
        {
            foreach (int number in Enumerable.Range(0, (WorkSize.MaxEntries / 2) + 1))
            {
                TestFile.Write(Path.Combine(call.Command.Folder, $"src/many/{number}/a.txt"), "");
            }

            return call.AnswerAsync("Done.");
        };

        Assert.Equal(FailReason.SizeLimit, (await run.RunToResultAsync()).Reason);
    }

    [Fact]
    public async Task Assert_build_output_does_not_count_for_the_size_limit()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = call =>
        {
            WriteEmptySpace(Path.Combine(call.Command.Folder, "src/Toolshed/bin/large.dll"), AboveTheLimit);
            return call.AnswerAsync("Done.");
        };

        Assert.True((await run.RunToResultAsync()).IsPassed);
    }

    [Fact]
    public async Task Assert_a_lost_session_above_the_size_limit_is_not_stored_and_its_work_not_kept()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = async call =>
        {
            await call.AskModelAsync();
            WriteEmptySpace(Path.Combine(call.Command.Folder, "src/large.bin"), AboveTheLimit);
            return new Lost("The sandbox is gone.");
        };

        Assert.IsType<Stopped>(await run.RunAsync());

        AssertNothingIsStored(run);
        string kept = Path.Combine(run.RunFolder, RunRecord.UnfinishedFolder);
        Assert.False(File.Exists(Path.Combine(kept, ResultStore.ChangeFile)), "The work is kept.");
    }

    private static void WriteEmptySpace(string file, long length)
    {
        TestFile.Write(file, "");
        using FileStream space = File.OpenWrite(file);
        space.SetLength(length);
    }
}
