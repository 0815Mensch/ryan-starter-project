using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class MockDisk
{
    public const long Floor = 10;

    public static DiskSpace Full { get; } = Create(() => 0);

    public static DiskSpace FilledOnceExists(string file) =>
        Create(() => File.Exists(file) ? 0 : long.MaxValue);

    public static DiskSpace Create(Func<long> readFreeBytes) =>
        new DiskSpace(readFreeBytes, Floor) { Interval = TimeSpan.FromMilliseconds(1) };
}
