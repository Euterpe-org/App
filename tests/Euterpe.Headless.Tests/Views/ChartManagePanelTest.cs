using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Labs.Controls;
using Euterpe.Abstractions;
using Euterpe.Features.Charting;
using Euterpe.Models.Charts;
using Euterpe.Proxies;
using TUnit.Assertions.Enums;

namespace Euterpe.Headless.Tests.Views;

[Category("ChartManagePanelTests")]
[TestSubject(typeof(ChartManagePanel))]
public sealed class ChartManagePanelTest : HeadlessTest
{
    [Test]
    public Task ApplyTemplate_ChartManagePanel_CreatesOneFilterPerDifficulty() => RunOnUI(async () =>
    {
        var difficulties = DifficultyToggles(Show())
            .Select(static toggle => toggle.GetVisualDescendants().OfType<DifficultyStar>().Single().Difficulty);

        await Assert.That(difficulties).IsEquivalentTo(
            ChartDifficultyExtensions.GetValues(),
            EqualityComparer<ChartDifficulty>.Default,
            CollectionOrdering.Matching);
    });

    [Test]
    public Task DifficultyFilter_Toggled_DimsTheStarWithoutResizingIt() => RunOnUI(async () =>
    {
        var toggle = DifficultyToggles(Show())[0];
        var star = toggle.GetVisualDescendants().OfType<DifficultyStar>().Single();
        var litSize = star.Bounds.Size;

        toggle.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        var dimmed = star.Opacity;
        var dimmedSize = star.Bounds.Size;

        toggle.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        using var _ = Assert.Multiple();
        await Assert.That(dimmed).IsLessThan(1);
        await Assert.That(dimmedSize).IsEqualTo(litSize);
        await Assert.That(star.Opacity).IsEqualTo(1);
    });

    [Test]
    public Task Charts_ReplacedWhileCoverIsPressed_RequiresANewClickToSelectReplacement() => RunOnUI(async () =>
    {
        var vm = new ChartManagePanelViewModel
        {
            AllChartsLoaded = true,
            IsSelectionMode = true,
            Playback = new(),
            Launcher = IPlatformLauncher.Mock(),
            ShareImportDialogService = null!,
            TopLevel = new TopLevelProxy { Logger = Mock.Logger<TopLevelProxy>() },
            AudioPlayerService = IAudioPlayerService.Mock(),
            ChartManageService = IChartManageService.Mock(),
            GameShareService = IGameShareService.Mock(),
            Logger = Mock.Logger<ChartManagePanelViewModel>(),
            MessageBoxService = IMessageBoxService.Mock(),
            NotificationService = INotificationService.Mock()
        };
        var view = new ChartManagePanel { DataContext = vm };
        var window = new Window { Content = view, Width = 1000, Height = 700 };
        var first = CreateChart(1);
        var replacement = CreateChart(2);
        first.IsSelected = true;

        try
        {
            window.Show();
            window.UpdateLayout();
            var grid = view.GetVisualDescendants().OfType<VirtualizingWrapPanel>().Single()
                .FindAncestorOfType<ItemsControl>()!;
            grid.ItemsSource = new[] { first };
            window.UpdateLayout();
            var coverButton = grid.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Command == vm.ActivateChartCommand);
            var point = coverButton.TranslatePoint(new Point(82, 82), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            await Assert.That(coverButton.IsPressed).IsTrue();

            grid.ItemsSource = new[] { replacement };
            window.UpdateLayout();
            window.MouseUp(point, MouseButton.Left);

            var card = grid.ContainerFromIndex(0)!;
            var checkbox = card.GetVisualDescendants().OfType<CheckBox>().Single();
            await Assert.That(checkbox.IsChecked).IsFalse();
            await Assert.That(first.IsSelected).IsTrue();
            await Assert.That(card.GetVisualDescendants().OfType<Button>()
                .Single(button => button.CommandParameter is string).CommandParameter).IsEqualTo(replacement.Chart.DetailUrl);

            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            await Assert.That(checkbox.IsChecked).IsTrue();
        }
        finally
        {
            window.Close();
        }
    });

    private static ChartManageItemViewModel CreateChart(int id) => new(new ChartDto
    {
        FolderName = $"Chart {id}",
        FolderPath = $"chart-{id}",
        Source = ChartSource.Online,
        Manifest = new Manifest
        {
            Cid = id,
            Files = [],
            Meta = new ManifestMeta { Name = $"Chart {id}", Author = "Author", Maps = [] }
        }
    });

    private static List<ToggleButton> DifficultyToggles(ChartManagePanel view) =>
        view.GetVisualDescendants()
            .OfType<ToggleButton>()
            .Where(static toggle => toggle.Classes.Contains("DifficultyFilter"))
            .ToList();

    private static ChartManagePanel Show()
    {
        var view = new ChartManagePanel();
        var window = new Window { Content = view, Width = 1000, Height = 700 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return view;
    }
}
