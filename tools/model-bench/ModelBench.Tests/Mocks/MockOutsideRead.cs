using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class MockOutsideRead
{
    public const string Named = "Read: /etc/x";

    private const string CallId = "toolu_outside";

    public static Finished Refused(SessionRequest request, Finished session) =>
        Add(request, session, GuardedCalls.FormatRefusal(CallId));

    public static Finished GotThrough(SessionRequest request, Finished session) =>
        Add(request, session, GuardedCalls.FormatResult(CallId, "root:x:0:0"));

    private static Finished Add(SessionRequest request, Finished session, string result)
    {
        string call = GuardedCalls.FormatFileCall(CallId, "Read", "/etc/x");
        GuardLog.AppendCall(
            Path.Combine(request.SettingsFile, "..", GuardHook.LogFileName),
            new GuardedCall(Assert.Single(Transcript.Read(call).ToolCalls), SessionOutputFolder: "", [Named]));
        return session with { Output = string.Join('\n', call, result, session.Output) };
    }
}
