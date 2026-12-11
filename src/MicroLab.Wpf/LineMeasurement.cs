namespace MicroLab.Wpf;

/// <summary>Линия измерения в нормализованных координатах изображения и её сохранённая длина в мкм.</summary>
public sealed record LineMeasurement(
    Guid Id,
    double StartX,
    double StartY,
    double EndX,
    double EndY,
    double DistanceMicrometers);
