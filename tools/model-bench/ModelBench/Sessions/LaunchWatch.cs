namespace ModelBench.Sessions;

public sealed class LaunchWatch(SessionRequest request)
{
    private bool _hasStarted;

    public bool AddAndCheckDifference(string outputLine)
    {
        if (_hasStarted || Transcript.Read(outputLine).LaunchSurface is not LaunchSurface surface)
        {
            return false;
        }

        _hasStarted = true;
        return surface.DescribeDifference(request).Length > 0;
    }
}
