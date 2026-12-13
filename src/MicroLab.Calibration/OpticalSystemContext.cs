namespace MicroLab.Calibration;

/// <summary>Выбранные камера, объектив и адаптер вместе с разрешениями, поддерживаемыми камерой.</summary>
public sealed class OpticalSystemContext
{
    public string CameraId { get; }
    public int ObjectiveMagnification { get; }
    /// <summary>Информационный параметр; учитывается в идентичности записи, но не преобразует масштаб.</summary>
    public double? CMountMagnification { get; }
    public IReadOnlySet<CalibrationResolution> SupportedResolutions { get; }

    public OpticalSystemContext(string cameraId, int objectiveMagnification, double? cMountMagnification,
        IEnumerable<CalibrationResolution> supportedResolutions)
    {
        ArgumentNullException.ThrowIfNull(supportedResolutions);
        var resolutionSet = new HashSet<CalibrationResolution>(supportedResolutions);
        if (resolutionSet.Count == 0)
            throw new ArgumentException("At least one camera-supported resolution is required.", nameof(supportedResolutions));

        // Reuse key validation for camera, objective and optional adapter data.
        _ = new CalibrationKey(cameraId, objectiveMagnification, cMountMagnification, 1, 1);
        CameraId = cameraId.Trim();
        ObjectiveMagnification = objectiveMagnification;
        CMountMagnification = cMountMagnification;
        SupportedResolutions = resolutionSet;
    }

    public bool Supports(CalibrationResolution resolution) => SupportedResolutions.Contains(resolution);

    public CalibrationKey CreateKey(CalibrationResolution resolution) =>
        new(CameraId, ObjectiveMagnification, CMountMagnification, resolution.Width, resolution.Height);
}
