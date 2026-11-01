using DynamicData;

namespace Euterpe.Tests.Core;

[Category("ChartManageServiceTests")]
[TestSubject(typeof(ChartManageService))]
public sealed partial class ChartManageServiceTest
{
    private const string ChartFolder = "/charts/A";

    private static ChartManageService CreateService(
        IChartLocalService localService,
        IGameDownloadManager? gameDownloadManager = null,
        IFileSystemService? fileSystemService = null) =>
        new()
        {
            GameConfig = new GameConfig(GameInfo.MuseDash),
            Archive = IArchiveService.Mock(),
            ChartLocalService = localService,
            FileSystemService = fileSystemService ?? IFileSystemService.Mock(),
            GameDownloadManager = gameDownloadManager ?? IGameDownloadManager.Mock(),
            Logger = Mock.Logger<ChartManageService>(),
            NotificationService = INotificationService.Mock()
        };

    private static ChartDto CreateChart(string name, ChartSource source = ChartSource.Offline, string folderPath = ChartFolder) =>
        new()
        {
            FolderPath = folderPath,
            FolderName = Path.GetFileName(folderPath),
            Source = source,
            Manifest = new Manifest
            {
                Schema = Manifest.CurrentSchema,
                Meta = new ManifestMeta { Name = name, Author = "author", Scene = "scene", Maps = new Dictionary<string, ManifestMap>() },
                Files = new Dictionary<string, ManifestFileEntry>()
            }
        };

    private sealed class FakeChartLocalService : IChartLocalService
    {
        private readonly Dictionary<string, ChartDto> _charts = [];

        public IEnumerable<string> GetChartFolderPaths(ChartSource source) =>
            _charts.Values.Where(chart => chart.Source == source).Select(chart => chart.FolderPath);

        public Task<ChartDto?> LoadChartFromPathAsync(string chartFolder, ChartSource source) =>
            Task.FromResult(_charts.GetValueOrDefault(chartFolder));

        public void Set(ChartDto chart) => _charts[chart.FolderPath] = chart;

        public void Remove(string folderPath) => _charts.Remove(folderPath);
    }
}
