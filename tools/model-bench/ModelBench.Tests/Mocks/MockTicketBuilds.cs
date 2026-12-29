using ModelBench.Authoring;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockTicketBuilds
{
    public static readonly ProcessOutcome Passed = new Finished(ExitCode: 0, Output: "passed", Errors: "");

    public static readonly ProcessOutcome TestsFailed =
        new Finished(ExitCode: 2, Output: "a test failed", Errors: "");

    public static readonly ProcessOutcome Hanging = new TimedOut(Output: "", Errors: "");

    public static MockBuildHost BuildingOnlyTheStart =>
        new MockBuildHost(command => IsStart(command.Folder)
            ? MockBuildHost.BuildQuicklyAsync(command)
            : MockBuildHost.Passing.RunAsync(command.Folder, command));

    public ProcessOutcome CheckOfStart { get; init; } = Passed;

    public ProcessOutcome HiddenOnStart { get; init; } = TestsFailed;

    public ProcessOutcome CheckOfReference { get; init; } = Passed;

    public ProcessOutcome CheckOfPlanted { get; init; } = Passed;

    public ProcessOutcome HiddenOnPlanted { get; init; } = TestsFailed;

    public Queue<ProcessOutcome> HiddenOnReference { get; } =
        new Queue<ProcessOutcome>(Enumerable.Repeat(Passed, SelfTest.ReferenceRuns));

    public MockBuildHost Host => new MockBuildHost(command => Task.FromResult<BuildRun>(new Ran(Answer(command))));

    public static ProcessOutcome CreateFailedBuild(params string[] errorCodes) =>
        new Finished(
            ExitCode: 1,
            Output: string.Concat(errorCodes.Select(code => $"Fee.cs(1,1): error {code}: broken\n")),
            Errors: "");

    public static bool IsStart(string folder) =>
        File.ReadAllText(Path.Combine(folder, MockRepository.CodeFile))
            .Contains(MockRepository.StartLine, StringComparison.Ordinal);

    private static bool IsReference(string folder) =>
        File.ReadAllText(Path.Combine(folder, MockRepository.CodeFile))
            .Contains(MockRepository.ProjectLine, StringComparison.Ordinal);

    public void FailLastReferenceRun()
    {
        HiddenOnReference.Clear();
        foreach (int run in Enumerable.Range(1, SelfTest.ReferenceRuns))
        {
            HiddenOnReference.Enqueue(run < SelfTest.ReferenceRuns ? Passed : TestsFailed);
        }
    }

    private ProcessOutcome Answer(ProcessRequest command) =>
        (IsStart(command.Folder), IsReference(command.Folder), IsCheck: command.FileName == "sh") switch
        {
            (true, _, true) => CheckOfStart,
            (true, _, false) => HiddenOnStart,
            (false, true, true) => CheckOfReference,
            (false, true, false) => HiddenOnReference.Dequeue(),
            (false, false, true) => CheckOfPlanted,
            (false, false, false) => HiddenOnPlanted,
        };
}
