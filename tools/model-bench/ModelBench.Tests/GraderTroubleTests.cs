using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GraderTroubleTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    private const string HiddenTests = "dotnet";

    private const string Check = "sh";

    private const string KilledLog = "the first try was killed";

    private const string FileOfTheModel = "src/Toolshed/Shelf.cs";

    private static readonly Ran Passed = new Ran(new Finished(ExitCode: 0, Output: "built", Errors: ""));

    private static readonly Ran Killed = new Ran(new Finished(ExitCode: 137, Output: KilledLog, Errors: ""));

    private static readonly Ran Filled = new Ran(new FilledDisk(Output: "", Errors: ""));

    private readonly TemporaryFolder _work = GraderFixture.CreateWorkFolder();

    private readonly List<string> _builds = [];

    public void Dispose() => _work.Dispose();

    [Theory]
    [InlineData(HiddenTests)]
    [InlineData(Check)]
    public async Task Assert_only_the_build_that_was_killed_is_made_again_and_its_second_result_counts(string killed)
    {
        Grader grader = CreateGrader(build => build.FileName == killed && IsFirst(killed) ? Killed : Passed);

        Grade grade = await GradeAsync(grader);

        GraderFixture.AssertPassed(grade);
        Assert.Equal(3, _builds.Count);
        Assert.Equal(2, _builds.Count(build => build == killed));
        Assert.Contains(KilledLog, grade.Log, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task Assert_a_drive_that_was_full_once_is_waited_for_and_fails_no_work(int readingsUntilFree)
    {
        int readings = 0;
        DiskSpace disk = MockDisk.Create(() =>
        {
            readings--;
            return readings >= 0 ? 0 : long.MaxValue;
        });
        Grader grader = CreateGrader(
            build =>
            {
                bool isFull = build.FileName == Check && IsFirst(Check);
                readings = isFull ? readingsUntilFree : 0;
                return isFull ? Filled : Passed;
            },
            disk);

        GraderFixture.AssertPassed(await GradeAsync(grader));
    }

    [Fact]
    public async Task Assert_a_drive_that_stays_full_gives_no_grade()
    {
        DiskSpace disk = MockDisk.Create(() => _builds.Contains(Check) ? 0 : long.MaxValue);
        Grader grader = CreateGrader(build => build.FileName == Check ? Filled : Passed, disk);

        await Assert.ThrowsAsync<DiskFullException>(() => GradeAsync(grader));
    }

    [Fact]
    public async Task Assert_a_reviewer_is_told_only_the_second_result_of_a_check_that_was_killed()
    {
        Grader grader = CreateGrader(_ => IsFirst(Check) ? Killed : Passed);

        CheckGrade check = await CheckAsync(grader);

        Assert.True(check.HasPassed, check.Log);
        Assert.DoesNotContain(KilledLog, check.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_work_that_kills_its_builds_every_time_has_failed()
    {
        Grader grader = CreateGrader(build => IsOfTheModel(build) ? Killed : Passed);

        Grade grade = await GradeAsync(grader);
        CheckGrade check = await CheckAsync(grader);

        Assert.Equal(FailReason.HiddenTestsFailed, grade.FailReason);
        Assert.False(grade.HasPassedCheck, grade.Log);
        Assert.False(check.HasPassed, check.Log);
    }

    [Fact]
    public async Task Assert_work_that_fills_the_drive_every_time_has_failed()
    {
        Grader grader = CreateGrader(build => IsOfTheModel(build) ? Filled : Passed);

        Grade grade = await GradeAsync(grader);

        Assert.Equal(FailReason.HiddenTestsFailed, grade.FailReason);
        Assert.False(grade.HasPassedCheck, grade.Log);
        Assert.Contains("floor", grade.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_computer_that_kills_the_unchanged_start_too_gives_no_grade()
    {
        Grader grader = CreateGrader(_ => Killed);

        await Assert.ThrowsAsync<InvalidOperationException>(() => GradeAsync(grader));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CheckAsync(grader));
    }

    [Fact]
    public async Task Assert_a_start_that_passed_earlier_is_checked_again_when_the_computer_has_trouble_again()
    {
        bool isStartKilled = false;
        MockBuildHost host = new MockBuildHost(build =>
            Task.FromResult<BuildRun>(IsOfTheModel(build) || isStartKilled ? Killed : Passed));
        Grader grader = new Grader(repository.Files, new CheckReusingBuildHost(host))
        {
            Disk = MockDisk.Create(() => long.MaxValue),
        };
        CheckGrade earlier = await CheckAsync(grader);
        isStartKilled = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => CheckAsync(grader));

        Assert.False(earlier.HasPassed, earlier.Log);
    }

    [Fact]
    public async Task Assert_the_log_names_the_warning_of_a_first_try_that_was_made_again()
    {
        const string warning = "The sandbox did not say whether it ran on.";
        Ran failed = new Ran(new Finished(ExitCode: 1, Output: "red", Errors: "")) { Warning = warning };
        Grader grader = CreateGrader(build => build.FileName == Check && IsFirst(Check) ? failed : Passed);

        Grade grade = await GradeAsync(grader);

        GraderFixture.AssertPassed(grade);
        Assert.Contains(warning, grade.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_real_test_program_that_is_killed_is_made_again()
    {
        Workspace model = repository.CreateCopy(_work);
        GraderFixture.Write(
            model,
            MockRepository.CodeFile,
            MockProject.MendedFee.Replace(
                "CountNotes() => 1;",
                "CountNotes() { System.Diagnostics.Process.GetCurrentProcess().Kill(); return 1; }",
                StringComparison.Ordinal));
        MockBuildHost host = new MockBuildHost(build =>
        {
            _builds.Add(build.FileName);
            return build.FileName == HiddenTests && IsFirst(HiddenTests)
                ? MockBuildHost.BuildQuicklyAsync(build)
                : Task.FromResult<BuildRun>(Passed);
        });

        Grade grade = await repository.GradeAsync(model, host);

        GraderFixture.AssertPassed(grade);
        Assert.Equal(2, _builds.Count(build => build == HiddenTests));
    }

    private static bool IsOfTheModel(ProcessRequest build) => File.Exists(Path.Combine(build.Folder, FileOfTheModel));

    private bool IsFirst(string program) => _builds.Count(build => build == program) == 1;

    private Grader CreateGrader(Func<ProcessRequest, BuildRun> build) =>
        CreateGrader(build, MockDisk.Create(() => long.MaxValue));

    private Grader CreateGrader(Func<ProcessRequest, BuildRun> build, DiskSpace disk)
    {
        MockBuildHost host = new MockBuildHost(command =>
        {
            _builds.Add(command.FileName);
            return Task.FromResult(build(command));
        });
        return new Grader(repository.Files, host) { Disk = disk };
    }

    private Task<Grade> GradeAsync(Grader grader) =>
        grader.GradeAsync(repository.Ticket, CreateWork(), GraderFixture.Generous);

    private Task<CheckGrade> CheckAsync(Grader grader) =>
        grader.CheckAsync(repository.Ticket, CreateWork(), GraderFixture.Generous);

    private Workspace CreateWork()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        GraderFixture.Write(model, FileOfTheModel, "public static class Shelf;");
        return model;
    }
}
