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
/// Кадр с камеры. Неизменяемый после создания: модули могут читать его из любых потоков.
/// Не меняйте <see cref="Data"/> — сделайте копию.
/// </summary>
public sealed class Frame
{
    public Frame(int width, int height, PixelFormat format, byte[] data, int stride, long sequence, DateTimeOffset timestamp)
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
    }

    public int Width { get; }
    public int Height { get; }
    public PixelFormat Format { get; }
    public byte[] Data { get; }
    /// <summary>Байт на строку (может быть больше Width * BytesPerPixel).</summary>
    public int Stride { get; }
    /// <summary>Порядковый номер кадра с момента запуска камеры.</summary>
    public long Sequence { get; }
    public DateTimeOffset Timestamp { get; }

    public int BytesPerPixel => Format.BytesPerPixel();
    public int PackedStride => Width * BytesPerPixel;
}
