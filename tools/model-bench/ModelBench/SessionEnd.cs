namespace ModelBench;

public abstract record SessionEnd(string SessionId, string Model, int Turns);

public sealed record FinishedSession(string SessionId, string Model, int Turns, string Answer)
    : SessionEnd(SessionId, Model, Turns);

public sealed record FailedSession(string SessionId, string Model, int Turns, string Reason)
    : SessionEnd(SessionId, Model, Turns);
