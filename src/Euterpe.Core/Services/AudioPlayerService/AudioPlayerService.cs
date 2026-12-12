using SoundFlow.Abstracts;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Components;

namespace Euterpe.Core;

internal sealed partial class AudioPlayerService : IAudioPlayerService
{
    private AudioPlaybackDevice? _device;
    private CancellationTokenSource? _playCts;
    private SoundPlayer? _player;

    public async Task PlayAsync(string key, string filePath)
    {
        StopPlayer();
        using var cts = new CancellationTokenSource();
        _playCts = cts;
        PlaybackState.Set(PlaybackStatus.Playing, key);

        try
        {
            var audio = await ReadAudioAsync(filePath, cts.Token).ConfigureAwait(true);
            var player = await Task.Run(() => CreatePlayer(audio), cts.Token).ConfigureAwait(true);
            if (_playCts != cts)
            {
                player.Dispose();
                return;
            }

            Activate(player);
        }
        catch (Exception ex)
        {
            if (_playCts == cts)
            {
                Logger.LogWarning(ex, "Failed to start audio playback for {FilePath}", filePath);
                Stop();
                NotificationService.ErrorLight(Notification_Content_Audio_Play_Failed);
            }
        }
        finally
        {
            if (_playCts == cts)
            {
                _playCts = null;
            }
        }
    }

    public void Pause()
    {
        _player?.Pause();
        if (PlaybackState.PlayingKey is { } key)
        {
            PlaybackState.Set(PlaybackStatus.Paused, key);
        }
    }

    public void Resume()
    {
        _player?.Play();
        if (PlaybackState.PlayingKey is { } key)
        {
            PlaybackState.Set(PlaybackStatus.Playing, key);
        }
    }

    public void Stop()
    {
        StopPlayer();
        PlaybackState.Set(PlaybackStatus.Idle, null);
    }

    public void Dispose()
    {
        Stop();
        _device?.Dispose();
        _device = null;
    }

    #region Injections

    public required AudioEngine Engine { get; init; }
    public required IFileSystemService FileSystemService { get; init; }
    public required PlaybackState PlaybackState { get; init; }
    public required ILogger<AudioPlayerService> Logger { get; init; }
    public required INotificationService NotificationService { get; init; }

    #endregion Injections
}
