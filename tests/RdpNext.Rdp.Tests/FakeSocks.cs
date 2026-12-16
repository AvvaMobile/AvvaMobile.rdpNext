using System.Net;
using System.Net.Sockets;

namespace RdpNext.Rdp.Tests;

// Tek bağlantı kabul eden SOCKS5: istenen adresi okur, "ulaşılamadı" der ve kapatır.
internal sealed class FakeSocks : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    public FakeSocks()
    {
        _listener.Start();
        Requested = Serve();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    // "adres:port"
    public Task<string> Requested { get; }

    private async Task<string> Serve()
    {
        using var client = await _listener.AcceptTcpClientAsync();
        var stream = client.GetStream();
        var head = await Read(stream, 2);
        await Read(stream, head[1]);
        await stream.WriteAsync(new byte[] { 5, 0 });
        var request = await Read(stream, 4);
        var host = request[3] == 1
            ? new IPAddress(await Read(stream, 4)).ToString()
            : System.Text.Encoding.ASCII.GetString(await Read(stream, (await Read(stream, 1))[0]));
        var port = await Read(stream, 2);
        await stream.WriteAsync(new byte[] { 5, 4, 0, 1, 0, 0, 0, 0, 0, 0 });
        return $"{host}:{port[0] << 8 | port[1]}";
    }

    private static async Task<byte[]> Read(NetworkStream stream, int count)
    {
        var buffer = new byte[count];
        await stream.ReadExactlyAsync(buffer);
        return buffer;
    }

    public void Dispose() => _listener.Dispose();
}
