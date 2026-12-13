namespace MicroLab.Calibration;

/// <summary>Разрешение кадра; номер режима камеры не входит в ключ калибровки.</summary>
public readonly record struct CalibrationResolution
{
    public int Width { get; }
    public int Height { get; }

    public CalibrationResolution(int width, int height)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        Width = width;
        Height = height;
    }

    public override string ToString() => $"{Width} × {Height}";
}
