namespace MicroLab.Calibration;

/// <summary>Физический размер пикселя по горизонтали и вертикали, в микрометрах на пиксель.</summary>
public sealed record CalibrationScale
{
    public double MicrometersPerPixelX { get; }
    public double MicrometersPerPixelY { get; }

    public CalibrationScale(double micrometersPerPixelX, double micrometersPerPixelY)
    {
        Validate(micrometersPerPixelX, nameof(micrometersPerPixelX));
        Validate(micrometersPerPixelY, nameof(micrometersPerPixelY));
        MicrometersPerPixelX = micrometersPerPixelX;
        MicrometersPerPixelY = micrometersPerPixelY;
    }

    private static void Validate(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value <= 0)
            throw new ArgumentOutOfRangeException(parameterName,
                "Pixel scale must be finite and greater than zero.");
    }
}
