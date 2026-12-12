using Avalonia.Threading;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Components;
using SoundFlow.Metadata.Models;
using SoundFlow.Providers;
using SoundFlow.Structs;

namespace Euterpe.Core;

internal sealed partial class AudioPlayerService
{
    private async Task<byte[]> ReadAudioAsync(string filePath, CancellationToken cancellationToken)
    {
        using var file = FileSystemService.TryOpenSharedReadFile(filePath) ?? throw new IOException(filePath);
        var audio = new byte[file.Length];
        await file.ReadExactlyAsync(audio, cancellationToken).ConfigureAwait(false);
        return audio;
    }

    private SoundPlayer CreatePlayer(byte[] audio)
    {
        var stream = new StreamDataProvider(Engine, new MemoryStream(audio, false), new ReadOptions
        {
            ReadTags = false,
            ReadAlbumArt = false,
            DurationAccuracy = DurationAccuracy.FastEstimate
        });
        var channels = stream.FormatInfo!.ChannelCount;
        var format = new AudioFormat
        {
            Format = stream.SampleFormat,
            Channels = channels,
            Layout = AudioFormat.GetLayoutFromChannels(channels),
            SampleRate = stream.SampleRate
        };

        var provider = new ResilientSoundDataProvider(stream, Logger);
        provider.EndOfStreamReached += OnEndOfStreamReached;
        return new SoundPlayer(Engine, format, provider);
    }

    private void OnEndOfStreamReached(object? sender, EventArgs args) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (ReferenceEquals(_player?.DataProvider, sender))
            {
                Stop();
            }
        });

    private void Activate(SoundPlayer player)
    {
        _player = player;
        EnsureDevice(player.Format).MasterMixer.AddComponent(player);
        if (PlaybackState.Status is PlaybackStatus.Playing)
        {
            player.Play();
        }

        Logger.LogInformation("Playing audio {PlayingKey}", PlaybackState.PlayingKey);
    }

    private AudioPlaybackDevice EnsureDevice(AudioFormat format)
    {
        if (_device is { } existing && existing.Format == format)
        {
            return existing;
        }

        var previous = _device;
        _device = null;
        previous?.Dispose();
        var device = Engine.InitializePlaybackDevice(null, format);
        try
        {
            device.Start();
        }
        catch
        {
            device.Dispose();
            throw;
        }

        return _device = device;
    }

    private void StopPlayer()
    {
        var loading = _playCts;
        _playCts = null;
        loading?.Cancel();

        if (_player is not { } player)
        {
            return;
        }

        _player = null;
        player.Pause();
        player.Parent?.RemoveComponent(player);
        player.Dispose();
    }
}
