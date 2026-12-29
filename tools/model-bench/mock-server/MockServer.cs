#:property PublishAot=false
#:property RestoreLockedMode=true
#:property MocksHash=6ed312bd2913
using System.Globalization;
using System.Text;
using ModelBench.Tests.Mocks;

namespace Tools;

internal static class MockServer
{
    private const int WrongCallExitCode = 2;

    private const string Usage =
        "Call: dotnet run tools/model-bench/mock-server/MockServer.cs -- --port <port> --script <file>";

    public static async Task<int> Main(string[] arguments)
    {
        if (arguments is not ["--port", string port, "--script", string script])
        {
            Console.WriteLine(Usage);
            return WrongCallExitCode;
        }

        MockStart start = new MockStart(
            MockScript.Read(await File.ReadAllTextAsync(script)),
            int.Parse(port, CultureInfo.InvariantCulture),
            request => Console.WriteLine($"{request.Path} {Encoding.UTF8.GetByteCount(request.Body)} bytes"));
        await using MockModelServer server = await MockModelServer.ListenAsync(start);
        Console.WriteLine($"Answering at {server.Address} until stopped with Ctrl+C.");
        await Task.Delay(Timeout.Infinite);
        return 0;
    }
}
