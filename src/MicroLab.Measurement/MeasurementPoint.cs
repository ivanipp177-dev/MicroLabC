namespace MicroLab.Measurement;

/// <summary>Точка в декартовой системе координат без зависимости от UI-фреймворка.</summary>
public readonly record struct MeasurementPoint(double X, double Y)
{
    public double DistanceTo(MeasurementPoint other)
    {
        double dx = other.X - X;
        double dy = other.Y - Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
