using System.Windows;

namespace MicroLab.Wpf;

/// <summary>Незамкнутая измеренная ломаная; вершины заданы нормализованными координатами изображения.</summary>
public sealed record PolylineMeasurement(
    Guid Id,
    Point[] Vertices,
    double LengthMicrometers);
