namespace MicroLab.Calibration;

public enum CalibrationValidityStatus
{
    Valid,
    AssumedCropSamePixelPitch,
    UnsupportedResolution,
    MissingCalibration,
}

/// <summary>Результат проверки калибровки для текущей оптической системы.</summary>
public sealed record CalibrationValidationResult(
    CalibrationValidityStatus Status,
    CalibrationRecord? Record)
{
    public bool IsValid => (Status is CalibrationValidityStatus.Valid or CalibrationValidityStatus.AssumedCropSamePixelPitch)
        && Record is not null;
    public bool IsExact => Status == CalibrationValidityStatus.Valid && Record is not null;
}
