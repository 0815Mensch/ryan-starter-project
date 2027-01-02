namespace ModelBench.Sessions;

// Not an InvalidOperationException or IOException: repeated runs would catch it, wait and try again.
public sealed class DiskFullException(string message) : Exception(message);
