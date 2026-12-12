namespace MicroLab.Measurement;

/// <summary>Измеренный эллипс в нормализованных координатах изображения.</summary>
public sealed record EllipseMeasurement(
    Guid Id,
    double CenterX,
    double CenterY,
    double SemiAxis1Fraction,
    double SemiAxis2Fraction,
    double AngleRadians,
    double SemiAxis1Micrometers,
    double SemiAxis2Micrometers) : IMeasurementFigure;
