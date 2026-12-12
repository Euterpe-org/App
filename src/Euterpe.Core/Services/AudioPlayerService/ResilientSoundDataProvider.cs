using SoundFlow.Enums;
using SoundFlow.Interfaces;
using SoundFlow.Metadata.Models;
using Lock = System.Threading.Lock;

namespace Euterpe.Core;

internal sealed class ResilientSoundDataProvider(ISoundDataProvider inner, ILogger logger) : ISoundDataProvider
{
    // Removing a mixer component does not drain a render callback already reading it.
    private readonly Lock _readLock = new();
    private bool _ended;

    public int Position => inner.Position;
    public int Length => -1;
    public bool CanSeek => false;
    public SampleFormat SampleFormat => inner.SampleFormat;
    public int SampleRate => inner.SampleRate;
    public bool IsDisposed => inner.IsDisposed;
    public SoundFormatInfo? FormatInfo => inner.FormatInfo;

    public event EventHandler<EventArgs>? EndOfStreamReached;

    public event EventHandler<PositionChangedEventArgs>? PositionChanged
    {
        add => inner.PositionChanged += value;
        remove => inner.PositionChanged -= value;
    }

    public int ReadBytes(Span<float> buffer)
    {
        Exception? failure = null;
        lock (_readLock)
        {
            if (_ended)
            {
                return 0;
            }

            try
            {
                var read = inner.ReadBytes(buffer);
                if (read > 0)
                {
                    return read;
                }
            }
            catch (Exception ex)
            {
                failure = ex;
            }

            _ended = true;
        }

        if (failure is not null)
        {
            logger.LogWarning(failure, "Audio decode failed; stopping preview playback");
        }

        EndOfStreamReached?.Invoke(this, EventArgs.Empty);
        return 0;
    }

    public void Seek(int offset) => throw new NotSupportedException();

    public void Dispose()
    {
        lock (_readLock)
        {
            _ended = true;
            inner.Dispose();
        }
    }
}
