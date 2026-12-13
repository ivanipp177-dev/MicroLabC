namespace MicroLab.Calibration;

/// <summary>Проверяет записи точным совпадением оптического ключа и разрешения.</summary>
public sealed class CalibrationService : ICalibrationService
{
    private readonly IReadOnlyDictionary<CalibrationKey, CalibrationRecord> _recordsByKey;

    public CalibrationService(IEnumerable<CalibrationRecord>? records = null)
    {
        _recordsByKey = (records ?? Enumerable.Empty<CalibrationRecord>())
            .GroupBy(record => record.Key)
            .ToDictionary(group => group.Key,
                group => group.OrderByDescending(record => record.CalibratedAt).First());
    }

    public CalibrationScale? GetScaleForCurrentMode(OpticalSystemContext opticalSystem,
        CalibrationResolution currentResolution)
    {
        CalibrationValidationResult result = Validate(opticalSystem, currentResolution);
        return result.IsValid ? result.Record!.Scale : null;
    }

    public CalibrationValidationResult Validate(OpticalSystemContext opticalSystem,
        CalibrationResolution currentResolution)
    {
        ArgumentNullException.ThrowIfNull(opticalSystem);
        if (!opticalSystem.Supports(currentResolution))
            return new CalibrationValidationResult(CalibrationValidityStatus.UnsupportedResolution, null);

        CalibrationKey key = opticalSystem.CreateKey(currentResolution);
        return _recordsByKey.TryGetValue(key, out CalibrationRecord? record)
            ? new CalibrationValidationResult(CalibrationValidityStatus.Valid, record)
            : new CalibrationValidationResult(CalibrationValidityStatus.MissingCalibration, null);
    }

    public bool IsCalibrationValid(OpticalSystemContext opticalSystem,
        CalibrationResolution currentResolution) => Validate(opticalSystem, currentResolution).IsValid;
}
