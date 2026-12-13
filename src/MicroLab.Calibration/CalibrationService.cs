namespace MicroLab.Calibration;

/// <summary>Точный поиск с явным fallback crop: сохраняется масштаб физического пикселя.</summary>
public sealed class CalibrationService : ICalibrationService
{
    private IReadOnlyDictionary<CalibrationKey, CalibrationRecord> _recordsByKey =
        new Dictionary<CalibrationKey, CalibrationRecord>();

    public CalibrationService(IEnumerable<CalibrationRecord>? records = null) =>
        ReplaceRecords(records ?? []);

    public void ReplaceRecords(IEnumerable<CalibrationRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var replacement = records
            .Where(record => record is not null)
            .GroupBy(record => record.Key)
            .ToDictionary(group => group.Key,
                group => group.OrderByDescending(record => record.CalibratedAt).First());
        Volatile.Write(ref _recordsByKey, replacement);
    }

    public CalibrationScale? GetScaleForCurrentMode(OpticalSystemContext opticalSystem,
        CalibrationResolution currentResolution)
    {
        CalibrationValidationResult result = Validate(opticalSystem, currentResolution);
        return result.IsValid ? result.Record!.Scale : null;
    }

    public CalibrationScale? GetScaleForImage(CalibrationKey? calibrationKey, CalibrationScale? savedScale,
        CalibrationResolution imageResolution)
    {
        if (calibrationKey is null || savedScale is null) return null;
        return calibrationKey.Width == imageResolution.Width && calibrationKey.Height == imageResolution.Height
            ? savedScale
            : null;
    }

    public CalibrationValidationResult Validate(OpticalSystemContext opticalSystem,
        CalibrationResolution currentResolution)
    {
        ArgumentNullException.ThrowIfNull(opticalSystem);
        if (!opticalSystem.Supports(currentResolution))
            return new CalibrationValidationResult(CalibrationValidityStatus.UnsupportedResolution, null);

        var records = Volatile.Read(ref _recordsByKey);
        CalibrationKey key = opticalSystem.CreateKey(currentResolution);
        if (records.TryGetValue(key, out CalibrationRecord? exact))
            return new CalibrationValidationResult(CalibrationValidityStatus.Valid, exact);

        // Explicit crop assumption: sensor pixel pitch is unchanged, so keep µm/px unchanged.
        // Do not scale by the image width; a smaller frame may be a crop, not a resized image.
        CalibrationRecord? reference = records.Values
            .Where(record => record.Key.CameraId == opticalSystem.CameraId &&
                record.Key.ObjectiveMagnification == opticalSystem.ObjectiveMagnification)
            .OrderByDescending(record => record.CalibratedAt)
            .FirstOrDefault();
        return reference is null
            ? new CalibrationValidationResult(CalibrationValidityStatus.MissingCalibration, null)
            : new CalibrationValidationResult(CalibrationValidityStatus.AssumedCropSamePixelPitch, reference);
    }

    public bool IsCalibrationValid(OpticalSystemContext opticalSystem,
        CalibrationResolution currentResolution) => Validate(opticalSystem, currentResolution).IsValid;
}
