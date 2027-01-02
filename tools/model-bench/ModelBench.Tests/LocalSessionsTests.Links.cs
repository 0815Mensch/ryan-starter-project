using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class LocalSessionsTests
{
    [Fact]
    public async Task Assert_a_link_in_place_of_the_copy_leads_to_no_file_of_the_computer()
    {
        const string secret = "the key of the shed";
        using TemporaryFolder outside = TemporaryFolder.Create("test-outside");
        TestFile.Write(Path.Combine(outside.Path, "secret.txt"), secret);
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = call =>
        {
            Directory.Delete(call.Command.Folder, recursive: true);
            LinkOrSkip.CreateFolderLink(call.Command.Folder, outside.Path);
            return call.AnswerAsync("Done.");
        };

        await run.RunToResultAsync();

        Assert.DoesNotContain(secret, run.ReadRunFile(ResultStore.ChangeFile), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(outside.Path, "secret.txt")), "The runner deleted through the link.");
    }

    [Fact]
    public async Task Assert_a_lost_session_whose_copy_became_a_link_brings_in_no_file_of_the_computer()
    {
        const string secret = "the key of the shed";
        using TemporaryFolder outside = TemporaryFolder.Create("test-outside");
        TestFile.Write(Path.Combine(outside.Path, "secret.txt"), secret);
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = async call =>
        {
            await call.AskModelAsync();
            Directory.Delete(call.Command.Folder, recursive: true);
            LinkOrSkip.CreateFolderLink(call.Command.Folder, outside.Path);
            return new Lost("The sandbox is gone.");
        };

        Assert.IsType<Stopped>(await run.RunAsync());

        string change = run.ReadRunFile($"{RunRecord.UnfinishedFolder}/{ResultStore.ChangeFile}");
        Assert.Contains("deleted file mode 100644", change, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, change, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(outside.Path, "secret.txt")), "The runner deleted through the link.");
    }

    [Theory]
    [InlineData("copy")]
    [InlineData("home")]
    [InlineData("tmp")]
    public async Task Assert_removing_the_traps_replaces_a_link_to_a_folder_of_the_computer(string folder)
    {
        using TemporaryFolder work = TemporaryFolder.Create("test-traps");
        using TemporaryFolder outside = TemporaryFolder.Create("test-outside");
        string shared = Path.Combine(work.Path, folder);
        LinkOrSkip.CreateFolderLink(shared, outside.Path);

        await SharedCopy.RemoveTrapsAsync(work.Path);

        Assert.Null(new DirectoryInfo(shared).LinkTarget);
        Assert.True(Directory.Exists(shared), "The folder is gone.");
    }

    [Theory]
    [InlineData("home")]
    [InlineData("tmp")]
    public async Task Assert_a_link_in_place_of_another_shared_folder_is_gone_before_the_next_session(string folder)
    {
        using TemporaryFolder outside = TemporaryFolder.Create("test-outside");
        await using MockLocalRun run = await MockLocalRun.StartAsync("gpt-oss:20b/gpt-oss:20b");
        Queue<string> replies = new Queue<string>(
            ["Done.", MockReviewedRun.FindsFault, "Fixed.", MockReviewedRun.FindsNothing]);
        List<string?> targets = [];
        run.Work = call =>
        {
            string shared = Path.Combine(call.Command.Folder, "..", folder);
            targets.Add(new DirectoryInfo(shared).LinkTarget);
            Directory.Delete(shared, recursive: true);
            LinkOrSkip.CreateFolderLink(shared, outside.Path);
            return call.AnswerAsync(replies.Dequeue());
        };

        await run.RunToResultAsync();

        Assert.Equal([null, null, null, null], targets);
    }

    [Fact]
    public async Task Assert_nothing_is_touched_in_a_work_folder_whose_sandbox_is_still_there()
    {
        using TemporaryFolder outside = TemporaryFolder.Create("test-outside");
        string workFolder = "";
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = call =>
        {
            workFolder = TemporaryFolder.LocateOwnerOf(call.Command.Folder);
            TestFile.Write(Path.Combine(workFolder, "home", "kept.txt"), "kept");
            Directory.Delete(call.Command.Folder, recursive: true);
            LinkOrSkip.CreateFolderLink(call.Command.Folder, outside.Path);
            TemporaryFolder.Leave(workFolder, "still there");
            throw new SandboxLeftException("still there");
        };

        await Assert.ThrowsAsync<SandboxLeftException>(run.RunAsync);

        Assert.Equal(outside.Path, new DirectoryInfo(Workspace.LocateCopyFolder(workFolder)).LinkTarget);
        Assert.True(File.Exists(Path.Combine(workFolder, "home", "kept.txt")), "The home was emptied.");
        Assert.False(Directory.Exists(Path.Combine(run.RunFolder, RunRecord.UnfinishedFolder)), "Work was taken over.");
        AssertNothingIsStored(run);
        LeftFolder.Remove(workFolder);
    }
}
