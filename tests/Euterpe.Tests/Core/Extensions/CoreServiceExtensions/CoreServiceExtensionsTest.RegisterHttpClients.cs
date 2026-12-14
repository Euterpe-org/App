using System.Net;
using System.Net.Sockets;
using Downloader;
using Euterpe.Core.Extensions;
using Euterpe.Core.Http.Clients;
using Euterpe.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Mocks.Http;

namespace Euterpe.Tests.Core.Extensions;

public sealed partial class CoreServiceExtensionsTest
{
    public static IEnumerable<string> HttpClientNames() => ["", nameof(EuterpeApi.Public), Refit.UniqueName.ForType<IEuterpeHealthClient>()];

    [Test]
    [MethodDataSource(nameof(HttpClientNames))]
    [Timeout(5_000)]
    public async Task RegisterHttpClients_IPv6Stalls_CompletesOverIPv4(string clientName, CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.RegisterHttpClients();
        services.AddHttpClient(clientName).UseSocketsHttpHandler(static (handler, _) => handler.UseProxy = false);
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);
        await CheckIPv4FallbackAsync(client.GetStringAsync, cancellationToken).ConfigureAwait(false);
    }

    [Test]
    [Timeout(5_000)]
    public async Task RegisterHttpClients_IPv6Stalls_DownloadsOverIPv4(CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.RegisterHttpClients();
        await using var provider = services.BuildServiceProvider();
        await using var downloader = provider.GetRequiredService<Func<DownloadService>>()();
        await CheckIPv4FallbackAsync(async (uri, token) =>
        {
            var proxy = HttpClient.DefaultProxy;
            Skip.Unless(proxy.IsBypassed(uri) || proxy.GetProxy(uri) is not { } route || route == uri, "Requires direct access to localhost");
            using var stream = await downloader.DownloadFileTaskAsync(uri.AbsoluteUri, token).ConfigureAwait(false);
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync(token).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);
    }

    private static async Task CheckIPv4FallbackAsync(Func<Uri, CancellationToken, Task<string>> fetch, CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync("localhost", cancellationToken).ConfigureAwait(false);
        Skip.Unless(addresses.Contains(IPAddress.IPv6Loopback) && addresses.Contains(IPAddress.Loopback), "Requires dual-stack localhost");

        using var stalled = new TcpListener(IPAddress.IPv6Loopback, 0);
        using var queued = await stalled.FillQueueAsync(cancellationToken).ConfigureAwait(false);
        var port = ((IPEndPoint)stalled.LocalEndpoint).Port;

        using var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(2));
        var request = fetch(new Uri($"http://localhost:{port}/file"), deadline.Token);
        while (!request.IsCompleted)
        {
            var accept = listener.AcceptTcpClientAsync(deadline.Token).AsTask();
            if (await Task.WhenAny(request, accept).ConfigureAwait(false) == request)
            {
                break;
            }

            using var connection = await accept.ConfigureAwait(false);
            var stream = connection.GetStream();
            using var reader = new StreamReader(stream);
            while (await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false) is { Length: > 0 }) { }
            await stream.WriteAsync("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: 2\r\n\r\nok"u8.ToArray(), deadline.Token).ConfigureAwait(false);
        }

        await Assert.That(await request.ConfigureAwait(false)).IsEqualTo("ok");
    }

    private static ServiceProvider BuildRefitPipelineProvider(
        string clientName,
        IAuthService authService,
        MockHttpHandler primary,
        INotificationService? notificationService = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.RegisterHttpClients();
        services.AddSingleton(authService);
        services.AddSingleton(notificationService ?? INotificationService.Mock());
        // Refit configures a per-name primary handler, so reconfigure the mock after registration.
        services.AddHttpClient(clientName).ConfigurePrimaryHttpMessageHandler(() => primary);
        return services.BuildServiceProvider();
    }

    [Test]
    public async Task RegisterHttpClients_Unauthorized_RenewsTokenOnceAndKeepsRequestId()
    {
        var auth = IAuthService.Mock();
        auth.GetAccessTokenAsync().Returns("expired");
        auth.RenewAccessTokenAsync(Any<string>()).Returns("renewed");
        var primary = Mock.HttpHandler();
        var manifest = primary.OnGet("/api/mods/app-manifest");
        manifest.Respond(HttpStatusCode.Unauthorized);
        manifest.RespondWithJson("[]");
        await using var provider = BuildRefitPipelineProvider(nameof(EuterpeApi.Mods), auth, primary);

        var mods = await provider.GetRequiredService<IEuterpeModClient>().GetModManifestAsync();

        using var assertions = Assert.Multiple();
        await Assert.That(mods).IsEmpty();
        await Assert.That(primary.Requests.Count).IsEqualTo(2);
        auth.RenewAccessTokenAsync("expired").WasCalled(Times.Once);
        await Assert.That(primary.Requests[0].Headers["Authorization"].Single()).IsEqualTo("Bearer expired");
        await Assert.That(primary.Requests[1].Headers["Authorization"].Single()).IsEqualTo("Bearer renewed");
        await Assert.That(primary.Requests[0].RequestUri!.AbsoluteUri).IsEqualTo("https://euterpe-org.com/api/mods/app-manifest");
        var firstRequestId = primary.Requests[0].Headers["X-Request-Id"].Single();
        var retryRequestId = primary.Requests[1].Headers["X-Request-Id"].Single();
        await Assert.That(Guid.TryParse(firstRequestId, out _)).IsTrue();
        await Assert.That(retryRequestId).IsEqualTo(firstRequestId);
    }

    [Test]
    public async Task RegisterHttpClients_TransientServerErrorRecovered_RetriesWithoutServerErrorNotification()
    {
        var auth = IAuthService.Mock();
        auth.GetAccessTokenAsync().Returns("token");
        var notification = INotificationService.Mock();
        var primary = Mock.HttpHandler();
        var manifest = primary.OnGet("/api/mods/app-manifest");
        manifest.Respond(HttpStatusCode.InternalServerError);
        manifest.RespondWithJson("[]");
        await using var provider = BuildRefitPipelineProvider(nameof(EuterpeApi.Mods), auth, primary, notification);

        var mods = await provider.GetRequiredService<IEuterpeModClient>().GetModManifestAsync();

        using var assertions = Assert.Multiple();
        await Assert.That(mods).IsEmpty();
        await Assert.That(primary.Requests.Count).IsEqualTo(2);
        notification.Warning(Any<string>(), Any<TimeSpan?>()).WasCalled(Times.Never);
    }
}
