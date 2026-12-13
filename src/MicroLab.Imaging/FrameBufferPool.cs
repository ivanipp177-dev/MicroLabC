using System.Buffers;

namespace MicroLab.Imaging;

/// <summary>
/// Reuses temporary pixel buffers. A lease must stay alive until all consumers have finished
/// reading the buffer; it returns storage to ArrayPool.Shared when disposed.
/// </summary>
public sealed class FrameBufferPool
{
    public static FrameBufferPool Shared { get; } = new();

    public FrameBufferLease Rent(int minimumLength)
    {
        if (minimumLength <= 0) throw new ArgumentOutOfRangeException(nameof(minimumLength));
        return new FrameBufferLease(ArrayPool<byte>.Shared.Rent(minimumLength), minimumLength);
    }

    public sealed class FrameBufferLease : IDisposable
    {
        private byte[]? _buffer;

        internal FrameBufferLease(byte[] buffer, int length)
        {
            _buffer = buffer;
            Length = length;
        }

        public int Length { get; }
        public byte[] Buffer => _buffer ?? throw new ObjectDisposedException(nameof(FrameBufferLease));
        public Memory<byte> Memory => Buffer.AsMemory(0, Length);
        public Span<byte> Span => Buffer.AsSpan(0, Length);

        public void Dispose()
        {
            byte[]? buffer = Interlocked.Exchange(ref _buffer, null);
            if (buffer is not null) ArrayPool<byte>.Shared.Return(buffer, clearArray: false);
        }
    }
}
