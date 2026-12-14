using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Euterpe.Core.Http;

internal static class HappyEyeballs
{
    private static readonly TimeSpan AttemptDelay = TimeSpan.FromMilliseconds(250);

    public static SocketsHttpHandler CreateHandler() => new() { ConnectCallback = ConnectAsync };

    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var endpoint = context.DnsEndPoint;
        var addresses = await Dns.GetHostAddressesAsync(endpoint.Host, endpoint.AddressFamily, cancellationToken).ConfigureAwait(false);
        return await ConnectAsync(addresses, endpoint.Port, cancellationToken).ConfigureAwait(false);
    }

    internal static async ValueTask<NetworkStream> ConnectAsync(IPAddress[] addresses, int port, CancellationToken cancellationToken) =>
        addresses.Length switch
        {
            0 => throw new SocketException((int)SocketError.HostNotFound),
            1 => await ConnectSocketAsync(addresses[0], port, cancellationToken).ConfigureAwait(false),
            _ => await RaceAsync(addresses, port, cancellationToken).ConfigureAwait(false)
        };

    private static async ValueTask<NetworkStream> RaceAsync(IPAddress[] addresses, int port, CancellationToken cancellationToken)
    {
        using var race = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var pending = new List<Task<NetworkStream>>(addresses.Length);
        var candidates = new AddressSequence(addresses);
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (candidates.HasNext)
                {
                    pending.Add(ConnectSocketAsync(candidates.TakeNext(), port, race.Token));
                }

                var completion = Task.WhenAny(pending);
                if (candidates.HasNext && !completion.IsCompleted)
                {
                    var delay = Task.Delay(AttemptDelay, race.Token);
                    if (await Task.WhenAny(completion, delay).ConfigureAwait(false) == delay)
                    {
                        continue;
                    }
                }

                var attempt = await completion.ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                pending.Remove(attempt);
                try
                {
                    return await attempt.ConfigureAwait(false);
                }
                catch (SocketException) when (candidates.HasNext || pending.Count > 0)
                {
                    // A failed attempt lets the next address start without waiting for the delay.
                }
            }
        }
        finally
        {
            await race.CancelAsync().ConfigureAwait(false);
            await DisposePendingAsync(pending).ConfigureAwait(false);
        }
    }

    private static async ValueTask DisposePendingAsync(List<Task<NetworkStream>> pending)
    {
        foreach (var attempt in pending)
        {
            await ((Task)attempt).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (attempt.IsCompletedSuccessfully)
            {
                // Another handshake can finish before cancellation reaches the socket.
                await attempt.Result.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private static async Task<NetworkStream> ConnectSocketAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(address, port, cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    [StructLayout(LayoutKind.Auto)]
    private struct AddressSequence(IPAddress[] addresses)
    {
        private AddressCursor _preferred = new(AddressFamily.InterNetworkV6);
        private AddressCursor _alternate = new(AddressFamily.InterNetwork);
        private int _taken;

        public readonly bool HasNext => _taken < addresses.Length;

        public IPAddress TakeNext()
        {
            var address = _preferred.TakeNext(addresses) ?? _alternate.TakeNext(addresses)!;
            (_preferred, _alternate) = (_alternate, _preferred);
            _taken++;
            return address;
        }
    }

    [StructLayout(LayoutKind.Auto)]
    private struct AddressCursor(AddressFamily family)
    {
        private int _index;

        public IPAddress? TakeNext(IPAddress[] addresses)
        {
            while (_index < addresses.Length)
            {
                var address = addresses[_index++];
                if (address.AddressFamily == family)
                {
                    return address;
                }
            }

            return null;
        }
    }
}
