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
        // Never listens: Linux then still lets a test listen on the port.
        Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, port: 0));
        return socket.LocalEndPoint is IPEndPoint found
            ? new ReservedPort(socket, found.Port)
            : throw new InvalidOperationException("The socket has no port.");
    }

    public void Dispose() => _socket.Dispose();
}
