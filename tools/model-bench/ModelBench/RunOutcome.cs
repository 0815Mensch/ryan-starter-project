using System.Text.Json.Serialization;

namespace ModelBench;

[JsonPolymorphic]
[JsonDerivedType(typeof(GradedRun), "graded")]
[JsonDerivedType(typeof(FailedRun), "failed")]
public abstract record RunOutcome;

public sealed record GradedRun(bool PassedHiddenTests, bool PassedCheck) : RunOutcome;

public sealed record FailedRun(string Reason) : RunOutcome;
