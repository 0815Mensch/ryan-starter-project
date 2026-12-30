using System.Net;

namespace ModelBench.Tests.Mocks;

internal static class MockServerError
{
    public static readonly ErrorAnswer RejectedToolCall =
        new ErrorAnswer(HttpStatusCode.InternalServerError, "error parsing tool call: raw='{'");
}
