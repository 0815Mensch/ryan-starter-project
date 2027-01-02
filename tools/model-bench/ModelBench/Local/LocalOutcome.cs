using ModelBench.Sessions;

namespace ModelBench.Local;

public static class LocalOutcome
{
    public static SessionOutcome Of(SessionOutcome session, ProxyUsage usage, bool isServerUp) => usage.Stop switch
    {
        ProxyStop.Unreachable => StopForTheServer(),
        ProxyStop.TurnCap => new ModelFailed(FailReason.TurnCap),
        ProxyStop.ContextLimit => new ModelFailed(FailReason.ContextLimit),
        _ when usage.HasCrashedLast => StopForTheServer(),
        _ => OfSession(session, usage, isServerUp),
    };

    private static SessionOutcome OfSession(SessionOutcome session, ProxyUsage usage, bool isServerUp) =>
        session switch
        {
            Broken when !isServerUp => StopForTheServer(),
            Broken { IsTimedOut: true } when usage.Requests > 0 => new ModelFailed(FailReason.TimeCap),
            Broken when usage.HasServerError => new ModelFailed(FailReason.ModelError),
            Broken when usage.HasAnswered => new ModelFailed(FailReason.WrapperError),
            _ => session,
        };

    private static Broken StopForTheServer() =>
        new Broken($"The model server at {OllamaServer.UsualAddress} stopped, crashed or cannot be reached.");
}
