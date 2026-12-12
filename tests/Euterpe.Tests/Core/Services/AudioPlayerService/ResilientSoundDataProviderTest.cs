using SoundFlow.Enums;
using SoundFlow.Interfaces;
using SoundFlow.Metadata.Models;

namespace Euterpe.Tests.Core;

[Category("ResilientSoundDataProviderTests")]
[TestSubject(typeof(ResilientSoundDataProvider))]
public sealed class ResilientSoundDataProviderTest
{
    private static ResilientSoundDataProvider CreateProvider(FakeSoundDataProvider inner) =>
        new(inner, Mock.Logger<AudioPlayerService>());

    [Test]
    public async Task ReadBytes_InnerSucceeds_PassesThrough()
    {
        var inner = new FakeSoundDataProvider { SamplesPerRead = 16 };
        using var provider = CreateProvider(inner);
        var events = 0;
        provider.EndOfStreamReached += (_, _) => events++;

        var read = provider.ReadBytes(new float[32]);

        await Assert.That(read).IsEqualTo(16);
        await Assert.That(provider.ReadBytes(new float[32])).IsEqualTo(16);
        await Assert.That(events).IsEqualTo(0);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ReadBytes_ThrowsOrReturnsZero_NotifiesOnceAndStopsRetrying(bool throws)
    {
        var inner = new FakeSoundDataProvider { ShouldThrow = throws };
        var provider = CreateProvider(inner);
        var senders = new List<object?>();
        provider.EndOfStreamReached += (sender, _) => senders.Add(sender);
        var buffer = new float[16];

        var first = provider.ReadBytes(buffer);
        var second = provider.ReadBytes(buffer);
        provider.Dispose();

        using var _ = Assert.Multiple();
        await Assert.That(first).IsEqualTo(0);
        await Assert.That(second).IsEqualTo(0);
        await Assert.That(inner.ReadCalls).IsEqualTo(1);
        await Assert.That(senders.Single()).IsSameReferenceAs(provider);
        await Assert.That(inner.IsDisposed).IsTrue();
        await Assert.That(provider.Length).IsEqualTo(-1);
        await Assert.That(provider.CanSeek).IsFalse();
    }

    [Test]
    public async Task Dispose_DuringRead_WaitsForReadAndRejectsLaterReads()
    {
        using var release = new ManualResetEventSlim();
        var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inner = new FakeSoundDataProvider
        {
            SamplesPerRead = 16,
            OnRead = () =>
            {
                reading.SetResult();
                release.Wait();
            }
        };
        var provider = CreateProvider(inner);
        var events = 0;
        provider.EndOfStreamReached += (_, _) => events++;
        var buffer = new float[16];
        var read = Task.Run(() => provider.ReadBytes(buffer));
        await reading.Task.ConfigureAwait(false);
        var dispose = Task.Run(() =>
        {
            disposing.SetResult();
            provider.Dispose();
        });
        await disposing.Task.ConfigureAwait(false);
        var completed = await Task.WhenAny(dispose, Task.Delay(100)).ConfigureAwait(false);
        release.Set();
        var count = await read.ConfigureAwait(false);
        await dispose.ConfigureAwait(false);

        using var assertions = Assert.Multiple();
        await Assert.That(completed == dispose).IsFalse();
        await Assert.That(count).IsEqualTo(16);
        await Assert.That(inner.IsDisposed).IsTrue();
        await Assert.That(provider.ReadBytes(buffer)).IsEqualTo(0);
        await Assert.That(inner.ReadCalls).IsEqualTo(1);
        await Assert.That(events).IsEqualTo(0);
    }

    private sealed class FakeSoundDataProvider : ISoundDataProvider
    {
        public bool ShouldThrow { get; init; }
        public int SamplesPerRead { get; init; }
        public int ReadCalls { get; private set; }

        public int Position => 0;
        public Action? OnRead { get; init; }
        public int Length => throw new InvalidOperationException();
        public bool CanSeek => false;
        public SampleFormat SampleFormat => SampleFormat.F32;
        public int SampleRate => 44100;
        public bool IsDisposed { get; private set; }
        public SoundFormatInfo? FormatInfo => null;

        public event EventHandler<EventArgs>? EndOfStreamReached
        {
            add { }
            remove { }
        }

        public event EventHandler<PositionChangedEventArgs>? PositionChanged
        {
            add { }
            remove { }
        }

        public int ReadBytes(Span<float> buffer)
        {
            ReadCalls++;
            OnRead?.Invoke();
            return ShouldThrow ? throw new InvalidDataException() : SamplesPerRead;
        }

        public void Seek(int offset)
        {
        }

        public void Dispose() => IsDisposed = true;
    }
}
