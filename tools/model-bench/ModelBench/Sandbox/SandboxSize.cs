namespace ModelBench.Sandbox;

public sealed record SandboxSize(int Processors, long MemoryMebibytes)
{
    private const long BytesPerMebibyte = 1024 * 1024;

    private const long LeastMebibytes = 4 * 1024;

    private const long MostMebibytes = 8 * 1024;

    public static SandboxSize OfThisComputer { get; } = Of(
        Environment.ProcessorCount,
        GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);

    // A grade runs two sandboxes at once, beside the model itself.
    public static SandboxSize Of(int processors, long memoryBytes) => new SandboxSize(
        Processors: Math.Max(1, processors / 2),
        MemoryMebibytes: Math.Clamp(memoryBytes / 4 / BytesPerMebibyte, LeastMebibytes, MostMebibytes));
}
