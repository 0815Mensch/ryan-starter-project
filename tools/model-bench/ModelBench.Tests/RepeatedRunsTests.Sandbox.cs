using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class RepeatedRunsTests
{
    private const string AnySandbox = "modelbench-oak";

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_sandbox_a_killed_call_left_is_removed_before_its_folder_is_emptied()
    {
        using MockSbx sbx = CreateSbxOrSkip();
        using TemporaryFolder killed = RecordKilledRun(out string leftover);
        sbx.WatchAtRemoval(leftover);
        MockSessions sessions = MockFixture("session.jsonl");

        await RunOnceAsync(sessions);

        Assert.Equal(["daemon status", $"rm {AnySandbox} --force"], sbx.Calls);
        Assert.True(sbx.WasThereAtRemoval, "The folder was emptied before the sandbox was removed.");
        Assert.False(File.Exists(leftover), "The folder was not emptied.");
        Assert.Empty(SandboxRecords.List(killed.Path));
        Assert.Single(sessions.Requests);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_sandbox_a_killed_call_left_stops_the_next_one_when_it_cannot_be_removed()
    {
        using MockSbx sbx = CreateSbxOrSkip();
        sbx.FailRemovals(2);
        using TemporaryFolder other = TemporaryFolder.Create("test-killed-too");
        string untouched = Path.Combine(other.Path, "untouched.txt");
        TestFile.Write(untouched, "left over");
        ResultStore.RecordWorkFolder(RunFolder, other.Path);
        using TemporaryFolder killed = RecordKilledRun(out string leftover);
        MockSessions sessions = MockFixture("session.jsonl");

        SandboxLeftException left = await Assert.ThrowsAsync<SandboxLeftException>(() => RunOnceAsync(sessions));

        Assert.Contains($"sbx rm {AnySandbox} --force", left.Message, StringComparison.Ordinal);
        Assert.Contains($" {killed.Path},", left.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(leftover), "The folder of the sandbox was emptied.");
        Assert.True(File.Exists(untouched), "Another folder of the run was emptied.");
        Assert.Empty(sessions.Requests);

        LeftFolder.Remove(killed.Path);
        await RunOnceAsync(sessions);

        Assert.Single(sessions.Requests);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_stopped_daemon_is_named_when_a_killed_call_left_a_sandbox()
    {
        using MockSbx sbx = CreateSbxOrSkip();
        sbx.StopDaemon();
        using TemporaryFolder killed = RecordKilledRun(out string leftover);

        SandboxLeftException left = await Assert.ThrowsAsync<SandboxLeftException>(() =>
            RunOnceAsync(MockFixture("session.jsonl")));

        Assert.Contains(SandboxProgram.HowToStartDaemon, left.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(leftover), "The folder was emptied.");
        LeftFolder.Remove(killed.Path);
    }

    [UnsupportedOSPlatform("windows")]
    private MockSbx CreateSbxOrSkip()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock sbx is a shell script.");
        MockSbx sbx = new MockSbx();
        _sandbox = sbx.CreateProgram();
        return sbx;
    }

    private TemporaryFolder RecordKilledRun(out string leftover)
    {
        TemporaryFolder killed = TemporaryFolder.Create("test-killed");
        leftover = Path.Combine(killed.Path, "copy", "leftover.txt");
        TestFile.Write(leftover, "left over");
        ResultStore.RecordWorkFolder(RunFolder, killed.Path);
        SandboxRecords.Add(killed.Path, AnySandbox);
        return killed;
    }
}
