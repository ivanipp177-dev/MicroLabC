namespace MicroLab.Measurement;

/// <summary>Измеренная окружность в нормализованных координатах изображения.</summary>
public sealed record CircleMeasurement(
    Guid Id,
    double CenterX,
    double CenterY,
    double RadiusFraction,
    double RadiusMicrometers) : IMeasurementFigure;
