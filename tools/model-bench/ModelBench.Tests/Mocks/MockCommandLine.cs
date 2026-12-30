using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers.Skills;

namespace ModelBench.Tests.Mocks;

internal static class MockCommandLine
{
    public static CommandLine Create(ISessionRunner sessions, TextWriter output) =>
        Create(sessions, output, SkillsLaunches.Usual);

    public static CommandLine Create(ISessionRunner sessions, TextWriter output, SkillsLaunches skillsLaunches) =>
        new CommandLine(sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), output)
        {
            SkillsLaunches = skillsLaunches,
            StartCheck = new MockStartCheck(),
            Time = new MockTime(DateTimeOffset.UnixEpoch),
        };
}
