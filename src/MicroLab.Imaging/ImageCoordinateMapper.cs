using MicroLab.Measurement;

namespace MicroLab.Imaging;

/// <summary>Maps runtime normalized image coordinates to canonical JSON pixel coordinates and back.</summary>
public static class ImageCoordinateMapper
{
    public static PixelMeasurementFigure ToPixels(IMeasurementFigure figure, int imageWidth, int imageHeight)
    {
        ValidateSize(imageWidth, imageHeight);
        ArgumentNullException.ThrowIfNull(figure);
        return figure switch
        {
            LineMeasurement item => new PixelLineFigure(item.Id,
                item.StartX * imageWidth, item.StartY * imageHeight,
                item.EndX * imageWidth, item.EndY * imageHeight, item.DistanceMicrometers),
            CircleMeasurement item => new PixelCircleFigure(item.Id,
                item.CenterX * imageWidth, item.CenterY * imageHeight,
                item.RadiusFraction * imageWidth, item.RadiusMicrometers),
            EllipseMeasurement item => new PixelEllipseFigure(item.Id,
                item.CenterX * imageWidth, item.CenterY * imageHeight,
                item.SemiAxis1Fraction * imageWidth, item.SemiAxis2Fraction * imageWidth,
                item.AngleRadians, item.SemiAxis1Micrometers, item.SemiAxis2Micrometers),
            FreeContourMeasurement item => new PixelFreeContourFigure(item.Id,
                item.Vertices.Select(point => new PixelPoint(point.X * imageWidth, point.Y * imageHeight)).ToArray(),
                item.AreaMicrometersSquared),
            RectangleMeasurement item => new PixelRectangleFigure(item.Id,
                item.CenterX * imageWidth, item.CenterY * imageHeight,
                item.HalfWidthFraction * imageWidth, item.HalfHeightFraction * imageWidth,
                item.AngleRadians, item.WidthMicrometers, item.HeightMicrometers),
            PolylineMeasurement item => new PixelPolylineFigure(item.Id,
                item.Vertices.Select(point => new PixelPoint(point.X * imageWidth, point.Y * imageHeight)).ToArray(),
                item.LengthMicrometers),
            _ => throw new NotSupportedException($"Неподдерживаемый тип измерения: {figure.GetType().FullName}"),
        };
    }

    public static IMeasurementFigure ToNormalized(PixelMeasurementFigure figure, int imageWidth, int imageHeight)
    {
        ValidateSize(imageWidth, imageHeight);
        ArgumentNullException.ThrowIfNull(figure);
        return figure switch
        {
            PixelLineFigure item => new LineMeasurement(item.Id,
                item.StartX / imageWidth, item.StartY / imageHeight,
                item.EndX / imageWidth, item.EndY / imageHeight, item.DistanceMicrometers),
            PixelCircleFigure item => new CircleMeasurement(item.Id,
                item.CenterX / imageWidth, item.CenterY / imageHeight,
                item.RadiusPixels / imageWidth, item.RadiusMicrometers),
            PixelEllipseFigure item => new EllipseMeasurement(item.Id,
                item.CenterX / imageWidth, item.CenterY / imageHeight,
                item.SemiAxis1Pixels / imageWidth, item.SemiAxis2Pixels / imageWidth,
                item.AngleRadians, item.SemiAxis1Micrometers, item.SemiAxis2Micrometers),
            PixelFreeContourFigure item => new FreeContourMeasurement(item.Id,
                item.Vertices.Select(point => new MeasurementPoint(point.X / imageWidth, point.Y / imageHeight)).ToArray(),
                item.AreaMicrometersSquared),
            PixelRectangleFigure item => new RectangleMeasurement(item.Id,
                item.CenterX / imageWidth, item.CenterY / imageHeight,
                item.HalfWidthPixels / imageWidth, item.HalfHeightPixels / imageWidth,
                item.AngleRadians, item.WidthMicrometers, item.HeightMicrometers),
            PixelPolylineFigure item => new PolylineMeasurement(item.Id,
                item.Vertices.Select(point => new MeasurementPoint(point.X / imageWidth, point.Y / imageHeight)).ToArray(),
                item.LengthMicrometers),
            _ => throw new NotSupportedException($"Неподдерживаемый тип измерения: {figure.GetType().FullName}"),
        };
    }

    public static PixelPoint ToPixels(double normalizedX, double normalizedY, int imageWidth, int imageHeight)
    {
        ValidateSize(imageWidth, imageHeight);
        return new PixelPoint(normalizedX * imageWidth, normalizedY * imageHeight);
    }

    public static (double X, double Y) ToNormalized(PixelPoint point, int imageWidth, int imageHeight)
    {
        ValidateSize(imageWidth, imageHeight);
        return (point.X / imageWidth, point.Y / imageHeight);
    }

    private static void ValidateSize(int imageWidth, int imageHeight)
    {
        if (imageWidth <= 0) throw new ArgumentOutOfRangeException(nameof(imageWidth));
        if (imageHeight <= 0) throw new ArgumentOutOfRangeException(nameof(imageHeight));
    }
}
