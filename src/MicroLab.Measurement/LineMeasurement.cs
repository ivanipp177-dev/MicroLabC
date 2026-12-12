namespace MicroLab.Measurement;

/// <summary>Измеренный отрезок в нормализованных координатах изображения.</summary>
public sealed record LineMeasurement(
    Guid Id,
    double StartX,
    double StartY,
    double EndX,
    double EndY,
    double DistanceMicrometers) : IMeasurementFigure;
