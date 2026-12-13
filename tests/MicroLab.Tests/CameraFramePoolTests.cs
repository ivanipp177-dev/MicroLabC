using MicroLab.Core;
using MicroLab.Imaging;

namespace MicroLab.Tests;

public class CameraFramePoolTests
{
    [Fact]
    public void BufferReturnsOnlyAfterPublisherAndLastLeaseRelease()
    {
        var pool = new CameraFramePool(maxBuffers: 1, maxBytes: 64);
        var bufferLease = pool.TryRent(16)!;
        byte[] storage = bufferLease.Buffer;
        storage[0] = 42;
        var frame = new Frame(2, 2, PixelFormat.Bgr32, storage, 8, 1, DateTimeOffset.UtcNow, bufferLease);
        var consumer = frame.AcquireLease();

        frame.Dispose();
        Assert.Null(pool.TryRent(16)); // consumer still holds the frame
        Assert.Equal(42, consumer.Frame.Data[0]);

        consumer.Dispose();
        using var returned = pool.TryRent(16);
        Assert.NotNull(returned);
        Assert.Same(storage, returned!.Buffer);
    }

    [Fact]
    public void PoolHasHardAllocationLimitAndRecoversAfterLeaseRelease()
    {
        var pool = new CameraFramePool(maxBuffers: 2, maxBytes: 32);
        var first = pool.TryRent(16)!;
        var second = pool.TryRent(16)!;
        Assert.Null(pool.TryRent(1));
        Assert.Equal(2, pool.AllocatedBuffers);
        Assert.Equal(32, pool.AllocatedBytes);

        Parallel.For(0, 8, _ => first.Dispose());
        using var reused = pool.TryRent(8);
        Assert.NotNull(reused);
        Assert.Equal(2, pool.AllocatedBuffers);
        second.Dispose();
    }

    [Fact]
    public void AcquireRacingPublisherReleaseNeverReturnsDisposedLease()
    {
        int ownerDisposals = 0;
        var frame = new Frame(1, 1, PixelFormat.Gray8, [77], 1, 1, DateTimeOffset.UtcNow,
            new CallbackDisposable(() => Interlocked.Increment(ref ownerDisposals)));
        var start = new ManualResetEventSlim();
        var tasks = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            start.Wait();
            for (int i = 0; i < 10_000; i++)
            {
                try
                {
                    using var lease = frame.AcquireLease();
                    Assert.Equal((byte)77, lease.Frame.Data[0]);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        })).ToArray();

        start.Set();
        frame.Dispose();
        Task.WaitAll(tasks);
        frame.Dispose();
        Assert.Equal(1, ownerDisposals);
    }

    private sealed class CallbackDisposable(Action callback) : IDisposable
    {
        private int _disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0) callback();
        }
    }
}
