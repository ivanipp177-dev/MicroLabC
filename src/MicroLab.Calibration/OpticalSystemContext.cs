namespace MicroLab.Calibration;

/// <summary>Выбранные камера, объектив и адаптер вместе с разрешениями, поддерживаемыми камерой.</summary>
public sealed class OpticalSystemContext
{
    public string CameraId { get; }
    public int ObjectiveMagnification { get; }
    /// <summary>Информационный параметр для анализа системы; не входит в ключ калибровки.</summary>
    public double? CMountMagnification { get; }
    public IReadOnlySet<CalibrationResolution> SupportedResolutions { get; }

    public OpticalSystemContext(string cameraId, int objectiveMagnification, double? cMountMagnification,
        IEnumerable<CalibrationResolution> supportedResolutions)
    {
        ArgumentNullException.ThrowIfNull(supportedResolutions);
        var resolutionSet = new HashSet<CalibrationResolution>(supportedResolutions);
        if (resolutionSet.Count == 0)
            throw new ArgumentException("At least one camera-supported resolution is required.", nameof(supportedResolutions));

        // Validate camera and objective through the calibration key; C-mount is informational only.
        _ = new CalibrationKey(cameraId, objectiveMagnification, 1, 1);
        if (cMountMagnification is { } cMount &&
            (!double.IsFinite(cMount) || cMount < 0.30 || cMount > 2.50))
            throw new ArgumentOutOfRangeException(nameof(cMountMagnification));
        CameraId = cameraId.Trim();
        ObjectiveMagnification = objectiveMagnification;
        CMountMagnification = cMountMagnification;
        SupportedResolutions = resolutionSet;
    }

    public bool Supports(CalibrationResolution resolution) => SupportedResolutions.Contains(resolution);

    public CalibrationKey CreateKey(CalibrationResolution resolution) =>
        new(CameraId, ObjectiveMagnification, resolution.Width, resolution.Height);
}
