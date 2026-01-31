using System.Net;
using System.Net.Sockets;

namespace PersistLauncher.Services;

public static class IPv4PreferredConnect
{
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        if (IPAddress.TryParse(context.DnsEndPoint.Host, out var ip))
            return await ConnectToAsync(new[] { ip }, context.DnsEndPoint.Port, ct);

        IPAddress[] addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);

        var ordered = addresses
            .OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1)
            .ToArray();

        return await ConnectToAsync(ordered, context.DnsEndPoint.Port, ct);
    }

    private static async Task<Stream> ConnectToAsync(IPAddress[] ips, int port, CancellationToken ct)
    {
        Exception? last = null;

        foreach (var ip in ips)
        {
            var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                using var reg = ct.Register(() =>
                {
                    try { socket.Dispose(); } catch { }
                });

                await socket.ConnectAsync(new IPEndPoint(ip, port), ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception ex)
            {
                last = ex;
                try { socket.Dispose(); } catch { }
            }
        }

        throw new HttpRequestException($"All connection attempts failed (tried IPv4 then IPv6) to port {port}.", last);
    }
}
