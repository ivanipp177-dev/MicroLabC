namespace MicroLab.Imaging;

/// <summary>
/// Ограниченный пул полноразмерных кадров камеры. В отличие от FrameBufferPool, пул не использует
/// ArrayPool.Shared и учитывает одновременно занятые и свободные массивы. Если все слоты удерживаются
/// потребителями, TryRent возвращает null: источник может пропустить кадр, не раздувая память.
/// </summary>
public sealed class CameraFramePool
{
    public static CameraFramePool Shared { get; } = new(maxBuffers: 4, maxBytes: 128L * 1024 * 1024);

    private readonly object _gate = new();
    private readonly List<byte[]> _available;
    private readonly int _maxBuffers;
    private readonly long _maxBytes;
    private int _allocatedBuffers;
    private long _allocatedBytes;

    public CameraFramePool(int maxBuffers, long maxBytes)
    {
        if (maxBuffers <= 0) throw new ArgumentOutOfRangeException(nameof(maxBuffers));
        if (maxBytes <= 0) throw new ArgumentOutOfRangeException(nameof(maxBytes));
        _maxBuffers = maxBuffers;
        _maxBytes = maxBytes;
        _available = new List<byte[]>(maxBuffers);
    }

    public int AllocatedBuffers { get { lock (_gate) return _allocatedBuffers; } }
    public long AllocatedBytes { get { lock (_gate) return _allocatedBytes; } }

    public FrameBufferLease? TryRent(int minimumLength)
    {
        if (minimumLength <= 0) throw new ArgumentOutOfRangeException(nameof(minimumLength));
        lock (_gate)
        {
            if (minimumLength > _maxBytes) return null;
            // Pick the smallest reusable buffer that fits to avoid wasting capacity.
            int selectedIndex = -1;
            for (int i = 0; i < _available.Count; i++)
            {
                if (_available[i].Length >= minimumLength &&
                    (selectedIndex < 0 || _available[i].Length < _available[selectedIndex].Length))
                    selectedIndex = i;
            }
            if (selectedIndex >= 0)
            {
                byte[] selected = _available[selectedIndex];
                _available.RemoveAt(selectedIndex);
                return new FrameBufferLease(this, selected, minimumLength);
            }

            // Idle buffers that are too small cannot satisfy this resolution; evict them so a
            // resolution change does not permanently strand all pool slots.
            while (_available.Count > 0 &&
                (_allocatedBuffers >= _maxBuffers || _allocatedBytes + minimumLength > _maxBytes))
            {
                byte[] obsolete = _available[^1];
                _available.RemoveAt(_available.Count - 1);
                _allocatedBuffers--;
                _allocatedBytes -= obsolete.Length;
            }

            if (_allocatedBuffers >= _maxBuffers || _allocatedBytes + minimumLength > _maxBytes) return null;
            var allocated = new byte[minimumLength];
            _allocatedBuffers++;
            _allocatedBytes += minimumLength;
            return new FrameBufferLease(this, allocated, minimumLength);
        }
    }

    private void Return(byte[] buffer)
    {
        lock (_gate)
        {
            if (_available.Count < _maxBuffers)
            {
                _available.Add(buffer);
                return;
            }
            _allocatedBuffers--;
            _allocatedBytes -= buffer.Length;
        }
    }

    public sealed class FrameBufferLease : IDisposable
    {
        private CameraFramePool? _pool;
        private byte[]? _buffer;

        internal FrameBufferLease(CameraFramePool pool, byte[] buffer, int length)
        {
            _pool = pool;
            _buffer = buffer;
            Length = length;
        }

        public int Length { get; }
        public byte[] Buffer => Volatile.Read(ref _buffer) ?? throw new ObjectDisposedException(nameof(FrameBufferLease));
        public Memory<byte> Memory => Buffer.AsMemory(0, Length);
        public Span<byte> Span => Buffer.AsSpan(0, Length);

        public void Dispose()
        {
            var pool = Interlocked.Exchange(ref _pool, null);
            if (pool is null) return;
            byte[]? buffer = Interlocked.Exchange(ref _buffer, null);
            if (buffer is not null) pool.Return(buffer);
        }
    }
}
