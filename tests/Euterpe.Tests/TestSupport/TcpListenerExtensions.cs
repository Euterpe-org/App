using System.Net;
using System.Net.Sockets;

namespace Euterpe.Tests.TestSupport;

internal static class TcpListenerExtensions
{
    public static async Task<TcpClient> FillQueueAsync(this TcpListener listener, CancellationToken cancellationToken)
    {
        // A full listen queue leaves the next TCP handshake pending.
        listener.Start(0);
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        var client = new TcpClient(endpoint.AddressFamily);
        await client.ConnectAsync(endpoint, cancellationToken).ConfigureAwait(false);
        return client;
    }
}
