using System.Net;
using System.Net.Sockets;

namespace ModelBench.Tests.Mocks;

internal sealed class ReservedPort : IDisposable
{
    private readonly Socket _socket;

    private ReservedPort(Socket socket, int number)
    {
        _socket = socket;
        Number = number;
    }

    public int Number { get; }

    public static ReservedPort Reserve()
    {
        Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, port: 0));
        int number = socket.LocalEndPoint is IPEndPoint found
            ? found.Port
            : throw new InvalidOperationException("The socket has no port.");

        // Windows lets nobody listen on a port another socket has, so there the port is only picked, not held.
        if (OperatingSystem.IsWindows())
        {
            socket.Dispose();
        }

        return new ReservedPort(socket, number);
    }

    public void Dispose() => _socket.Dispose();
}
