namespace MicroLab.Calibration;

/// <summary>
/// Точный контекст, к которому относится калибровка.
/// C-mount magnification is recorded for optical-system identity/upgrade analysis;
/// it is not used to derive the measured pixel scales by this model.
/// </summary>
public sealed record CalibrationKey
{
    public string CameraId { get; }
    public int ObjectiveMagnification { get; }
    public double? CMountMagnification { get; }
    public int Width { get; }
    public int Height { get; }

    public CalibrationKey(string cameraId, int objectiveMagnification, double? cMountMagnification,
        int width, int height)
    {
        if (string.IsNullOrWhiteSpace(cameraId))
            throw new ArgumentException("Camera ID must be specified.", nameof(cameraId));
        if (objectiveMagnification <= 0)
            throw new ArgumentOutOfRangeException(nameof(objectiveMagnification));
        if (cMountMagnification is { } cMount &&
            (!double.IsFinite(cMount) || cMount < 0.30 || cMount > 2.50))
            throw new ArgumentOutOfRangeException(nameof(cMountMagnification),
                "C-mount magnification must be between 0.30 and 2.50, or omitted.");
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

        CameraId = cameraId.Trim();
        ObjectiveMagnification = objectiveMagnification;
        CMountMagnification = cMountMagnification;
        Width = width;
        Height = height;
    }
}
