using System.Runtime.Versioning;

namespace ModelBench.Tests.Mocks;

internal static class MockClaude
{
    [UnsupportedOSPlatform("windows")]
    public static Dictionary<string, string> Write(string folder, string script)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock is a shell script.");
        TestFile.WriteProgram(Path.Combine(folder, "claude"), $"#!/bin/sh\n{script}\n");
        string path = Environment.GetEnvironmentVariable("PATH") ?? "";
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PATH"] = folder + Path.PathSeparator + path,
        };
    }
}
