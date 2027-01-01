namespace ModelBench.Machines;

public delegate Task<string> ReadProgram(string fileName, IReadOnlyList<string> arguments);
