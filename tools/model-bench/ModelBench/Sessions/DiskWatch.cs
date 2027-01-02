namespace ModelBench.Sessions;

internal sealed class DiskWatch
{
    private readonly DiskSpace _disk;

    private readonly bool _hadRoom;

    private long? _freeBytesWhenFilled;

    private DiskWatch(DiskSpace disk, bool hadRoom)
    {
        _disk = disk;
        _hadRoom = hadRoom;
    }

    public static DiskWatch Start(DiskSpace disk) => new DiskWatch(disk, hadRoom: !disk.IsBelowFloor);

    public long? FindFreeBytesWhenFilled()
    {
        if (_hadRoom && _freeBytesWhenFilled is null)
        {
            long freeBytes = _disk.ReadFreeBytes();
            _freeBytesWhenFilled = freeBytes < _disk.FloorBytes ? freeBytes : null;
        }

        return _freeBytesWhenFilled;
    }

    public async Task WaitUntilFilledAsync(CancellationToken stop)
    {
        while (FindFreeBytesWhenFilled() is null)
        {
            await Task.Delay(_disk.Interval, stop);
        }
    }
}
