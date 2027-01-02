using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class MockClaude
{
    public static Dictionary<string, string> Write(string folder, string script)
    {
        TestFile.WriteProgram(Path.Combine(folder, "claude"), $"#!/bin/sh\n{script}\n");

        // A real session gets these from its user too, and Windows needs some of them to start the program.
        Dictionary<string, string> environment = PassedVariables
            .Select(UserEnvironment.Read())
            .ToDictionary(UserEnvironment.VariableNames);
        environment["PATH"] = folder + Path.PathSeparator + environment.GetValueOrDefault("PATH", "");
        return environment;
    }
}
