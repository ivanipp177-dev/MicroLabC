using System.Windows;

namespace MicroLab.Wpf;

/// <summary>Замкнутый измеренный контур; вершины хранятся в нормализованных координатах изображения.</summary>
public sealed record FreeContourMeasurement(
    Guid Id,
    Point[] Vertices,
    double AreaMicrometersSquared);
