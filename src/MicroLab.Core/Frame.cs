namespace MicroLab.Core;

/// <summary>Формат пикселей кадра. Bgr32 — родной формат WPF (WriteableBitmap, PixelFormats.Bgr32).</summary>
public enum PixelFormat
{
    Bgr32,
    Bgr24,
    Gray8,
}

public static class PixelFormatExtensions
{
    public static int BytesPerPixel(this PixelFormat f) => f switch
    {
        PixelFormat.Bgr32 => 4,
        PixelFormat.Bgr24 => 3,
        PixelFormat.Gray8 => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(f)),
    };
}

/// <summary>
/// Immutable frame metadata and pixel buffer. Camera publishers own one reference and release it
/// when a newer frame replaces this one. Consumers must acquire and dispose a <see cref="FrameLease"/>;
/// the backing buffer may be returned to a pool as soon as the publisher and all leases release it.
/// </summary>
public sealed class Frame : IDisposable
{
    private IDisposable? _bufferOwner;
    private int _referenceCount = 1; // publisher's reference
    private int _publisherReleased;

    public Frame(int width, int height, PixelFormat format, byte[] data, int stride,
        long sequence, DateTimeOffset timestamp, IDisposable? bufferOwner = null)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (stride < width * format.BytesPerPixel()) throw new ArgumentOutOfRangeException(nameof(stride));
        if (data.Length < (long)stride * height) throw new ArgumentException("Буфер меньше размера кадра.", nameof(data));
        Width = width;
        Height = height;
        Format = format;
        Data = data;
        Stride = stride;
        Sequence = sequence;
        Timestamp = timestamp;
        _bufferOwner = bufferOwner;
    }

    public int Width { get; }
    public int Height { get; }
    public PixelFormat Format { get; }
    /// <summary>Пиксели кадра. Читать можно только пока жив publisher или удерживается FrameLease.</summary>
    public byte[] Data { get; }
    /// <summary>Байт на строку (может быть больше Width * BytesPerPixel).</summary>
    public int Stride { get; }
    /// <summary>Порядковый номер кадра с момента запуска камеры.</summary>
    public long Sequence { get; }
    public DateTimeOffset Timestamp { get; }

    public int BytesPerPixel => Format.BytesPerPixel();
    public int PackedStride => Width * BytesPerPixel;

    /// <summary>Взять дополнительное владение кадром; владелец обязан вызвать Dispose.</summary>
    public FrameLease AcquireLease()
    {
        if (!TryAcquireLease(out FrameLease? lease))
            throw new ObjectDisposedException(nameof(Frame), "Время жизни кадра завершено.");
        return lease!;
    }

    internal bool TryAcquireLease(out FrameLease? lease)
    {
        while (true)
        {
            int references = Volatile.Read(ref _referenceCount);
            if (references <= 0)
            {
                lease = null;
                return false;
            }
            if (references == int.MaxValue) throw new InvalidOperationException("Переполнение счётчика владения кадром.");
            if (Interlocked.CompareExchange(ref _referenceCount, references + 1, references) == references)
            {
                lease = new FrameLease(this);
                return true;
            }
        }
    }

    internal void ReleaseLease() => ReleaseReference();

    private void ReleaseReference()
    {
        int remaining = Interlocked.Decrement(ref _referenceCount);
        if (remaining < 0) throw new InvalidOperationException("Кадр освобождён больше одного раза.");
        if (remaining == 0)
            Interlocked.Exchange(ref _bufferOwner, null)?.Dispose();
    }

    /// <summary>Освобождает ссылку издателя. Повторный вызов безопасен.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _publisherReleased, 1) == 0)
            ReleaseReference();
    }
}

/// <summary>
/// Временное владение опубликованным кадром. Пока lease не освобождён, буфер кадра не может
/// вернуться в пул и быть перезаписан следующим кадром камеры.
/// </summary>
public sealed class FrameLease : IDisposable
{
    private Frame? _frame;

    internal FrameLease(Frame frame) => _frame = frame;

    public Frame Frame => Volatile.Read(ref _frame)
        ?? throw new ObjectDisposedException(nameof(FrameLease));

    public void Dispose()
    {
        Interlocked.Exchange(ref _frame, null)?.ReleaseLease();
    }
}
