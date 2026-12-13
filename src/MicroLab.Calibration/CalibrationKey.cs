namespace MicroLab.Calibration;

/// <summary>Точный ключ калибровки. C-mount намеренно не входит в ключ.</summary>
public sealed record CalibrationKey
{
    public string CameraId { get; }
    public int ObjectiveMagnification { get; }
    public int Width { get; }
    public int Height { get; }

    public CalibrationKey(string cameraId, int objectiveMagnification, int width, int height)
    {
        if (string.IsNullOrWhiteSpace(cameraId))
            throw new ArgumentException("Camera ID must be specified.", nameof(cameraId));
        if (objectiveMagnification <= 0)
            throw new ArgumentOutOfRangeException(nameof(objectiveMagnification));
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

        CameraId = cameraId.Trim();
        ObjectiveMagnification = objectiveMagnification;
        Width = width;
        Height = height;
    }
}
