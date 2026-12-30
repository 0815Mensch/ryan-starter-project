using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;

namespace ModelBench.Tests.Mocks;

internal static class MockSkillsLaunches
{
    public static SkillsLaunches WithoutQwen { get; } = new SkillsLaunches(
        SkillsLaunches.Usual.Launches.Where(entry => entry.Key != Wrapper.Qwen).ToDictionary());
}
