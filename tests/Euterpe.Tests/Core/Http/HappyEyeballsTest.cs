using System.Net;
using System.Net.Sockets;
using Euterpe.Core.Http;
using Euterpe.Tests.TestSupport;

namespace Euterpe.Tests.Core.Http;

[Category("HappyEyeballsTests")]
[TestSubject(typeof(HappyEyeballs))]
public sealed class HappyEyeballsTest
{
    [Test]
    [Timeout(5_000)]
    public async Task ConnectAsync_BothFamiliesReachableWithIPv4ListedFirst_PrefersIPv6(CancellationToken cancellationToken)
    {
        Skip.Unless(Socket.OSSupportsIPv6 && Socket.OSSupportsIPv4, "Requires dual-stack loopback");
        using var ipv6 = new TcpListener(IPAddress.IPv6Loopback, 0);
        ipv6.Start();
        var port = ((IPEndPoint)ipv6.LocalEndpoint).Port;
        using var ipv4 = new TcpListener(IPAddress.Loopback, port);
        ipv4.Start();

        using var stream = await HappyEyeballs.ConnectAsync([IPAddress.Loopback, IPAddress.IPv6Loopback], port, cancellationToken).ConfigureAwait(false);
        await Assert.That(stream.Socket.RemoteEndPoint).IsEqualTo(ipv6.LocalEndpoint);
    }

    [Test]
    [Timeout(10_000)]
    public async Task ConnectAsync_AllAddressesRefuse_ThrowsSocketException(CancellationToken cancellationToken)
    {
        using var first = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        first.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)first.LocalEndPoint!).Port;
        var other = IPAddress.Parse("127.0.0.2");
        using var second = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        second.Bind(new IPEndPoint(other, port));

        await Assert.That(async () =>
        {
            using var stream = await HappyEyeballs.ConnectAsync([IPAddress.Loopback, other], port, cancellationToken).ConfigureAwait(false);
        }).Throws<SocketException>();
    }

    [Test]
    [Timeout(5_000)]
    public async Task ConnectAsync_FirstIPv4Stalls_ConnectsToNextIPv4(CancellationToken cancellationToken)
    {
        using var stalled = new TcpListener(IPAddress.Loopback, 0);
        using var queued = await stalled.FillQueueAsync(cancellationToken).ConfigureAwait(false);
        var port = ((IPEndPoint)stalled.LocalEndpoint).Port;
        var reachable = IPAddress.Parse("127.0.0.2");
        using var listener = new TcpListener(reachable, port);
        listener.Start();

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(1));
        using var stream = await HappyEyeballs.ConnectAsync([IPAddress.Loopback, reachable], port, deadline.Token).ConfigureAwait(false);
        using var peer = await listener.AcceptTcpClientAsync(deadline.Token).ConfigureAwait(false);
        await stream.WriteAsync("ok"u8.ToArray(), deadline.Token).ConfigureAwait(false);
        var received = new byte[2];
        await peer.GetStream().ReadExactlyAsync(received, deadline.Token).ConfigureAwait(false);
        await Assert.That(received.AsSpan().SequenceEqual("ok"u8)).IsTrue();
    }

    [Test]
    [Timeout(5_000)]
    public async Task ConnectAsync_CancelDuringStalledHandshake_ThrowsCancellation(CancellationToken cancellationToken)
    {
        using var stalled = new TcpListener(IPAddress.Loopback, 0);
        using var queued = await stalled.FillQueueAsync(cancellationToken).ConfigureAwait(false);
        var port = ((IPEndPoint)stalled.LocalEndpoint).Port;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var connection = HappyEyeballs.ConnectAsync([IPAddress.Loopback, IPAddress.Parse("127.0.0.2")], port, stop.Token);
        await stop.CancelAsync().ConfigureAwait(false);

        await Assert.That(async () =>
        {
            using var stream = await connection.ConfigureAwait(false);
        }).Throws<OperationCanceledException>();
    }
}
