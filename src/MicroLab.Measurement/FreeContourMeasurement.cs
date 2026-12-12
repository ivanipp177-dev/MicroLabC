namespace MicroLab.Measurement;

/// <summary>Замкнутый измеренный контур; вершины хранятся в нормализованных координатах изображения.</summary>
public sealed record FreeContourMeasurement(
    Guid Id,
    MeasurementPoint[] Vertices,
    double AreaMicrometersSquared) : IMeasurementFigure;
