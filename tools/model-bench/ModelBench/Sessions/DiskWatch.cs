namespace ModelBench.Sessions;

// Tells whether the drive went below the floor while one program ran. A program that started below it,
// such as a clean-up command, is never blamed.
internal sealed class DiskWatch
{
    private readonly DiskSpace _disk;

    private readonly bool _hadRoom;

    private bool _hasFilled;

    private DiskWatch(DiskSpace disk, bool hadRoom)
    {
        _disk = disk;
        _hadRoom = hadRoom;
    }

    public static DiskWatch Start(DiskSpace disk) => new DiskWatch(disk, hadRoom: !disk.IsBelowFloor);

    public bool HasFilled()
    {
        _hasFilled = _hasFilled || (_hadRoom && _disk.IsBelowFloor);
        return _hasFilled;
    }

    public async Task WaitUntilFilledAsync(CancellationToken stop)
    {
        while (!HasFilled())
        {
            await Task.Delay(_disk.Interval, stop);
        }
    }
}
