using System.Diagnostics;
using System.Runtime.Versioning;
using ModelBench.Copies;

namespace ModelBench.Tests;

[UnsupportedOSPlatform("windows")]
public sealed class TestFileTests : IDisposable
{
    private const int ProgramCount = 1000;

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-programs");

    public TestFileTests() => Assert.SkipWhen(OperatingSystem.IsWindows(), "The programs are shell scripts.");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Assert_a_program_starts_right_after_it_was_written_while_others_start() =>
        Parallel.For(fromInclusive: 0, toExclusive: ProgramCount, WriteAndStart);

    [Fact]
    public void Assert_a_program_that_cannot_be_written_is_named()
    {
        string folderInTheWay = _folder.Path;

        InvalidOperationException problem = Assert.Throws<InvalidOperationException>(
            () => TestFile.WriteProgram(folderInTheWay, "#!/bin/sh\n"));

        Assert.Equal($"{folderInTheWay} was not written.", problem.Message);
    }

    private void WriteAndStart(int number)
    {
        string program = Path.Combine(_folder.Path, $"program-{number}");
        TestFile.WriteProgram(program, "#!/bin/sh\n");
        using Process started = Process.Start(program);
        started.WaitForExit();
    }
}
