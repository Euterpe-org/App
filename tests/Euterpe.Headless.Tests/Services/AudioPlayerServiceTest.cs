using Euterpe.Abstractions;
using Euterpe.Core;
using Euterpe.Core.Audio.Codecs;
using Euterpe.Features.Charting;
using Euterpe.Models.Charts;
using Euterpe.Models.Playback;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Backends.MiniAudio.Devices;
using SoundFlow.Components;
using SoundFlow.Interfaces;
using SoundFlow.Structs;

namespace Euterpe.Headless.Tests.Services;

[Category("AudioPlayerServiceTests")]
[TestSubject(typeof(AudioPlayerService))]
public sealed class AudioPlayerServiceTest : HeadlessTest
{
    private static AudioPlayerService CreateService(TestEngine engine, INotificationService? notifications = null)
    {
        var files = IFileSystemService.Mock();
        var tone = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Tone.ogg"));
        files.TryOpenSharedReadFile(Any<string>()).Returns(() => new MemoryStream(tone, false));
        return new AudioPlayerService
        {
            Engine = engine,
            FileSystemService = files,
            PlaybackState = new PlaybackState(),
            NotificationService = notifications ?? INotificationService.Mock(),
            Logger = Mock.Logger<AudioPlayerService>()
        };
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public Task PlayAsync_SupersededConstruction_CannotReplaceReplayOrNotify(bool fail) => RunOnUI(async () =>
    {
        using var engine = new TestEngine();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var factory = new GateFactory(entered, release, fail);
        engine.RegisterCodecFactory(factory);
        var notifications = INotificationService.Mock();
        using var service = CreateService(engine, notifications);
        var pending = service.PlayAsync("A", "A");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await service.PlayAsync("B", "B");
            await service.PlayAsync("A", "A");
        }
        finally
        {
            release.Set();
        }

        await pending;
        await Assert.That(service.PlaybackState.PlayingKey).IsEqualTo("A");
        await Assert.That(service.PlaybackState.Status).IsEqualTo(PlaybackStatus.Playing);
        await Assert.That(engine.Player.DataProvider.IsDisposed).IsFalse();
        if (!fail)
        {
            await Assert.That(factory.FirstDecoder!.IsDisposed).IsTrue();
        }

        notifications.ErrorLight(Any<string>(), Any<TimeSpan?>()).WasCalled(Times.Never);
    });

    [Test]
    public Task ActivateChartAsync_LoadingAndReplay_HonorsPauseAndRejectsOldEnd() => RunOnUI(async () =>
    {
        using var engine = new TestEngine();
        engine.RegisterCodecFactory(new VorbisCodecFactory());
        using var service = CreateService(engine);
        var panel = new ChartManagePanelViewModel
        {
            Playback = service.PlaybackState,
            AudioPlayerService = service,
            ChartManageService = IChartManageService.Mock(),
            Launcher = IPlatformLauncher.Mock(),
            GameShareService = IGameShareService.Mock(),
            MessageBoxService = IMessageBoxService.Mock(),
            NotificationService = INotificationService.Mock(),
            Logger = Mock.Logger<ChartManagePanelViewModel>(),
            ShareImportDialogService = null!,
            TopLevel = null!
        };
        var item = new ChartManageItemViewModel(new ChartDto
        {
            FolderName = "A",
            FolderPath = "A",
            Manifest = new Manifest { Files = new() { ["music.ogg"] = new() } }
        });
        var activate = panel.ActivateChartCommand;
        var pending = activate.ExecuteAsync(item);
        var busy = !activate.CanExecute(item);
        service.Pause();
        await pending;
        await Assert.That(busy).IsTrue();
        await Assert.That(service.PlaybackState.Status).IsEqualTo(PlaybackStatus.Paused);
        await Assert.That(engine.Player.State == SoundFlow.Enums.PlaybackState.Playing).IsFalse();
        await activate.ExecuteAsync(item);
        await Assert.That(engine.Player.State).IsEqualTo(SoundFlow.Enums.PlaybackState.Playing);
        var original = engine.Player;
        Drain(original);
        service.Stop();
        // Pump only the replay continuation so the old normal-priority end stays queued.
        Task replay;
        using (AvaloniaSynchronizationContext.Ensure(DispatcherPriority.Send))
        {
            replay = service.PlayAsync("A", "A");
            SpinWait.SpinUntil(() =>
            {
                Dispatcher.UIThread.RunJobs(DispatcherPriority.Send);
                return replay.IsCompleted;
            }, TimeSpan.FromSeconds(5));
        }

        await Assert.That(replay.IsCompletedSuccessfully).IsTrue();
        await Assert.That(engine.Player.State).IsEqualTo(SoundFlow.Enums.PlaybackState.Playing);
        Dispatcher.UIThread.RunJobs();
        await Assert.That(original.DataProvider.IsDisposed).IsTrue();
        await Assert.That(service.PlaybackState.Status).IsEqualTo(PlaybackStatus.Playing);
        Drain(engine.Player);
        service.Pause();
        await WaitUntil(() => service.PlaybackState.Status == PlaybackStatus.Idle);
        await Assert.That(service.PlaybackState.PlayingKey).IsNull();
        await Assert.That(engine.Device!.MasterMixer.Components.Count).IsEqualTo(0);
    });

    private static void Drain(SoundPlayer player)
    {
        var buffer = new float[1024];
        while (player.DataProvider.ReadBytes(buffer) > 0)
        {
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public Task PlayAsync_DeviceFailure_RetriesAndCanStopWithoutCallbacks(bool failStart) => RunOnUI(async () =>
    {
        using var engine = new TestEngine { FailInitialize = !failStart, FailStart = failStart };
        engine.RegisterCodecFactory(new VorbisCodecFactory());
        var notifications = INotificationService.Mock();
        var service = CreateService(engine, notifications);
        await service.PlayAsync("A", "A");
        await Assert.That(service.PlaybackState.Status).IsEqualTo(PlaybackStatus.Idle);
        await Assert.That(service.PlaybackState.PlayingKey).IsNull();
        notifications.ErrorLight(Any<string>(), Any<TimeSpan?>()).WasCalled(Times.Once);
        if (failStart)
        {
            await Assert.That(engine.Device!.IsDisposed).IsTrue();
        }

        engine.FailInitialize = engine.FailStart = false;
        await service.PlayAsync("A", "A");
        var device = engine.Device!;
        var first = engine.Player;
        await service.PlayAsync("B", "B");
        await Assert.That(first.DataProvider.IsDisposed).IsTrue();
        await Assert.That(engine.Device).IsSameReferenceAs(device);
        await Assert.That(service.PlaybackState.PlayingKey).IsEqualTo("B");
        service.Stop();
        await Assert.That(device.IsDisposed).IsFalse();
        await service.PlayAsync("B", "B");
        service.Dispose();
        await Assert.That(device.IsDisposed).IsTrue();
        await Assert.That(service.PlaybackState.Status).IsEqualTo(PlaybackStatus.Idle);
    });

    private sealed class TestEngine : MiniAudioEngine
    {
        public bool FailInitialize { get; set; }
        public bool FailStart { get; set; }
        public TestDevice? Device { get; private set; }
        public SoundPlayer Player => (SoundPlayer)Device!.MasterMixer.Components.Single();

        public override AudioPlaybackDevice InitializePlaybackDevice(DeviceInfo? deviceInfo, AudioFormat format, DeviceConfig? config = null) =>
            FailInitialize ? throw new IOException() : Device = new TestDevice(this, format);
    }

    private sealed class TestDevice(TestEngine engine, AudioFormat format) : AudioPlaybackDevice(engine, format, new MiniAudioDeviceConfig())
    {
        public override void Start() => IsRunning = engine.FailStart ? throw new IOException() : true;
        public override void Stop() => IsRunning = false;
        public override void Dispose() => IsDisposed = true;
    }

    private sealed class GateFactory(TaskCompletionSource entered, ManualResetEventSlim release, bool fail) : ICodecFactory
    {
        private readonly VorbisCodecFactory _factory = new();
        public ISoundDecoder? FirstDecoder { get; private set; }
        public string FactoryId => _factory.FactoryId;
        public IReadOnlyCollection<string> SupportedFormatIds => _factory.SupportedFormatIds;
        public int Priority => _factory.Priority;

        public ISoundDecoder? CreateDecoder(Stream stream, string formatId, AudioFormat format)
        {
            if (!entered.TrySetResult())
            {
                return _factory.CreateDecoder(stream, formatId, format);
            }

            release.Wait();
            return FirstDecoder = fail ? throw new InvalidDataException() : _factory.CreateDecoder(stream, formatId, format);
        }

        public ISoundDecoder TryCreateDecoder(Stream stream, out AudioFormat detectedFormat, AudioFormat? hintFormat = null) =>
            throw new NotSupportedException();

        public ISoundEncoder? CreateEncoder(Stream stream, string formatId, AudioFormat format) => null;
    }
}
