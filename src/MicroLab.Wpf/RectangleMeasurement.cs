namespace MicroLab.Wpf;

/// <summary>Измеренный прямоугольник в нормализованных координатах изображения.</summary>
public sealed record RectangleMeasurement(
    Guid Id,
    double CenterX,
    double CenterY,
    double HalfWidthFraction,
    double HalfHeightFraction,
    double AngleRadians,
    double WidthMicrometers,
    double HeightMicrometers);
