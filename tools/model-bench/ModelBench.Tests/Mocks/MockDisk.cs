using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class MockDisk
{
    public static DiskSpace Full { get; } = new DiskSpace(() => 0, FloorBytes: 1);

    public static DiskSpace FilledOnceExists(string file) =>
        new DiskSpace(() => File.Exists(file) ? 0 : long.MaxValue, FloorBytes: 1);
}
