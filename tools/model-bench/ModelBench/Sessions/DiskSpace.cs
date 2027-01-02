using System.Globalization;

namespace ModelBench.Sessions;

public sealed record DiskSpace(Func<long> ReadFreeBytes, long FloorBytes)
{
    private const long BytesPerGibibyte = 1024 * 1024 * 1024;

    private const int FloorsForSession = 2;

    private const int MostReadings = 10;

    private const long UsualFloorBytes = 2 * BytesPerGibibyte;

    public static DiskSpace OfTemporaryFolder { get; } = new DiskSpace(
        () => new DriveInfo(Path.GetTempPath()).AvailableFreeSpace,
        UsualFloorBytes);

    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(1);

    public bool IsBelowFloor => ReadFreeBytes() < FloorBytes;

    public void ThrowIfBelowFloor() => ThrowIfBelow(FloorBytes);

    public void ThrowIfNoRoomForSession() => ThrowIfBelow(FloorsForSession * FloorBytes);

    // Some file systems free the space of a deleted file only after a while.
    public async Task<bool> HasFreeAgainAsync(long bytes)
    {
        for (int reading = 1; reading < MostReadings && ReadFreeBytes() < bytes; reading++)
        {
            await Task.Delay(Interval);
        }

        return ReadFreeBytes() >= bytes;
    }

    public DiskFullException DescribeFull() => DescribeBelow(FloorBytes);

    private void ThrowIfBelow(long bytes)
    {
        if (ReadFreeBytes() < bytes)
        {
            throw DescribeBelow(bytes);
        }
    }

    private static DiskFullException DescribeBelow(long bytes)
    {
        string needed = (bytes / (double)BytesPerGibibyte).ToString("0.#", CultureInfo.InvariantCulture);
        return new DiskFullException(
            $"Less than {needed} GiB are free on the drive of the temporary folder ({Path.GetTempPath()}). "
                + "Free up space and start again. Nothing was stored for this run.");
    }
}
