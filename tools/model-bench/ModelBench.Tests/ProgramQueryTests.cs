using ModelBench.Machines;

namespace ModelBench.Tests;

public sealed class ProgramQueryTests
{
    [Fact]
    public async Task Assert_the_output_of_a_program_that_ends_well_is_given()
    {
        string output = await RunShellAsync("echo card", ProgramQuery.UsualLimit);

        Assert.Equal("card\n", output);
    }

    [Fact]
    public async Task Assert_a_program_that_fails_gives_nothing()
    {
        string output = await RunShellAsync("echo card; exit 1", ProgramQuery.UsualLimit);

        Assert.Empty(output);
    }

    [Fact]
    public async Task Assert_a_program_that_takes_too_long_gives_nothing()
    {
        string output = await RunShellAsync("echo card; sleep 60", TimeSpan.FromSeconds(1));

        Assert.Empty(output);
    }

    [Fact]
    public async Task Assert_a_missing_program_gives_nothing()
    {
        ReadProgram readProgram = CreateReader(ProgramQuery.UsualLimit);

        Assert.Empty(await readProgram("modelbench-no-such-program", []));
    }

    private static Task<string> RunShellAsync(string script, TimeSpan limit)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "sh is not on the PATH of Windows.");
        return CreateReader(limit)("sh", ["-c", script]);
    }

    private static ReadProgram CreateReader(TimeSpan limit)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PATH"] = Environment.GetEnvironmentVariable("PATH") ?? "",
        };
        return ProgramQuery.WithEnvironment(environment, limit);
    }
}
