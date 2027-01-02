using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers.Skills;

namespace ModelBench.Tests.Mocks;

internal static class MockCommandLine
{
    public static CommandLine Create(ISessionRunner sessions, TextWriter output) =>
        Create(sessions, output, SkillsLaunches.Usual);

    public static CommandLine Create(ISessionRunner sessions, TextWriter output, SkillsLaunches skillsLaunches) =>
        Create(sessions, output, skillsLaunches, DiskSpace.OfTemporaryFolder);

    public static CommandLine Create(ISessionRunner sessions, TextWriter output, DiskSpace disk) =>
        Create(sessions, output, SkillsLaunches.Usual, disk);

    private static CommandLine Create(
        ISessionRunner sessions,
        TextWriter output,
        SkillsLaunches skillsLaunches,
        DiskSpace disk) =>
        new CommandLine(sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), output)
        {
            SkillsLaunches = skillsLaunches,
            Disk = disk,
            StartCheck = new MockStartCheck(),
            Time = new MockTime(DateTimeOffset.UnixEpoch),
        };
}
