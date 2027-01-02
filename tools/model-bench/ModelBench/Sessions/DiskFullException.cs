namespace ModelBench.Sessions;

public sealed class DiskFullException(string message) : Exception(message);
