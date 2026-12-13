namespace MicroLab.Calibration;

/// <summary>Поиск точной калибровки и проверка её применимости к текущему режиму.</summary>
public interface ICalibrationService
{
    CalibrationScale? GetScaleForCurrentMode(OpticalSystemContext opticalSystem,
        CalibrationResolution currentResolution);

    CalibrationValidationResult Validate(OpticalSystemContext opticalSystem,
        CalibrationResolution currentResolution);

    bool IsCalibrationValid(OpticalSystemContext opticalSystem,
        CalibrationResolution currentResolution);
}
