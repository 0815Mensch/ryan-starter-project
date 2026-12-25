namespace ModelBench;

public sealed record RunResult(
    string Ticket,
    string Setup,
    string Fingerprint,
    int Turns,
    IReadOnlyDictionary<string, Usage> Usage,
    RunOutcome Outcome);
