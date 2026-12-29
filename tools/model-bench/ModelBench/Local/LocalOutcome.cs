using ModelBench.Sessions;

namespace ModelBench.Local;

// How a session of a local model ended, by what its wrapper reported and what the proxy saw.
public static class LocalOutcome
{
    public static SessionOutcome Of(SessionOutcome session, ProxyUsage usage, bool isServerUp) => usage.Stop switch
    {
        ProxyStop.Unreachable => StopForTheServer(),
        ProxyStop.TurnCap => new ModelFailed(FailReason.TurnCap),
        ProxyStop.ContextLimit => new ModelFailed(FailReason.ContextLimit),
        _ => OfSession(session, usage, isServerUp),
    };

    // Only a session that broke is judged again: a time cap or a finished session stands.
    private static SessionOutcome OfSession(SessionOutcome session, ProxyUsage usage, bool isServerUp) =>
        session switch
        {
            Broken when !isServerUp => StopForTheServer(),
            Broken when usage.HasServerError => new ModelFailed(FailReason.ModelError),
            Broken when usage.Requests > 0 => new ModelFailed(FailReason.WrapperError),
            _ => session,
        };

    private static Broken StopForTheServer() =>
        new Broken($"The model server at {OllamaServer.UsualAddress} stopped or cannot be reached.");
}
