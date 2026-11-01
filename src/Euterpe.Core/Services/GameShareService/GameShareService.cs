namespace Euterpe.Core;

internal sealed class GameShareService : IGameShareService
{
    private const string ShareLinkPrefix = ISystemAssociationSetup.DeepLinkScheme + "://share/";

    public string CreateChartShareLink(IReadOnlyCollection<int> chartIds)
    {
        var package = new GameSharePackage
        {
            SchemaVersion = Manifest.CurrentSchema,
            GameId = GameInfo.Id,
            ChartIds = [.. chartIds]
        };

        return ShareLinkPrefix + MessagePackSerialization.SerializeGameSharePackage(package).ToBase64Url();
    }

    public GameSharePackage? TryParseShareLink(string text)
    {
        var code = text.Trim();
        if (code.StartsWith(ShareLinkPrefix, StringComparison.OrdinalIgnoreCase))
        {
            code = code[ShareLinkPrefix.Length..];
        }

        try
        {
            var package = MessagePackSerialization.DeserializeGameSharePackage(code.FromBase64Url());
            return package is { SchemaVersion: Manifest.CurrentSchema, ChartIds.Length: <= GameSharePackage.MaximumChartCount }
                ? package
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<BulkItemResult>> ImportAsync(
        GameSharePackage package,
        IProgress<BatchProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (package.GameId != GameInfo.Id)
        {
            throw new InvalidOperationException($"Cannot import a {package.GameId} share package into {GameInfo.Id}.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        await ChartManageService.InitializeChartsAsync().ConfigureAwait(false);
        var chartIds = package.ChartIds
            .Select(static chartId => chartId.ToString(CultureInfo.InvariantCulture))
            .ToArray();

        return await ChartManageService.DownloadChartsAsync(chartIds, progress, cancellationToken).ConfigureAwait(false);
    }

    #region Injections

    public required GameInfo GameInfo { get; init; }
    public required IChartManageService ChartManageService { get; init; }
    public required IMessagePackSerializationService MessagePackSerialization { get; init; }

    #endregion Injections
}
