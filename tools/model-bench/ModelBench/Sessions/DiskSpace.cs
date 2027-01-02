using System.Globalization;

namespace ModelBench.Sessions;

public sealed record DiskSpace(Func<long> ReadFreeBytes, long FloorBytes)
{
    private const long BytesPerGibibyte = 1024 * 1024 * 1024;

    private const long UsualFloorBytes = 2 * BytesPerGibibyte;

    public static DiskSpace OfTemporaryFolder { get; } = new DiskSpace(
        () => new DriveInfo(Path.GetTempPath()).AvailableFreeSpace,
        UsualFloorBytes);

    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(1);

    public bool IsBelowFloor => ReadFreeBytes() < FloorBytes;

    public void ThrowIfBelowFloor()
    {
        if (IsBelowFloor)
        {
            string floor = (FloorBytes / (double)BytesPerGibibyte).ToString("0.#", CultureInfo.InvariantCulture);
            throw new DiskFullException(
                $"Less than {floor} GiB are free on the drive of the temporary folder ({Path.GetTempPath()}). "
                    + "Free up space and start again. Nothing was stored for this run.");
        }
    }
}
