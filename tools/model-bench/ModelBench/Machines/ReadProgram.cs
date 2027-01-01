namespace ModelBench.Machines;

// Gives "" for a program that cannot be started, ends badly or gives no answer in time.
public delegate Task<string> ReadProgram(string fileName, IReadOnlyList<string> arguments);
