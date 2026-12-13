namespace MicroLab.Calibration;

public enum CalibrationValidityStatus
{
    Valid,
    UnsupportedResolution,
    MissingCalibration,
}

/// <summary>Результат проверки калибровки для текущей оптической системы.</summary>
public sealed record CalibrationValidationResult(
    CalibrationValidityStatus Status,
    CalibrationRecord? Record)
{
    public bool IsValid => Status == CalibrationValidityStatus.Valid && Record is not null;
}
