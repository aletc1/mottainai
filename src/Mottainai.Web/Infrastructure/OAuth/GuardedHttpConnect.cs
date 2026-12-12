using System.Net;
using System.Net.Sockets;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// The connect step of the metadata fetch: resolve the name, refuse the connection unless EVERY address is public, and connect to the address that was just
/// checked. Checking and connecting on the same lookup is what stops DNS rebinding. TLS is still negotiated for the original host name.
/// </summary>
public static class GuardedHttpConnect
{
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await Dns.GetHostAddressesAsync(host, cancellationToken);
        if (addresses.Length == 0 || !addresses.All(PublicAddress.IsPublic))
        {
            throw new HttpRequestException("The address is not a public one.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
