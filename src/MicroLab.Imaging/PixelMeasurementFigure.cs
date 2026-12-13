using System.Text.Json.Serialization;

namespace MicroLab.Imaging;

/// <summary>Base image-pixel geometry saved in an image sidecar. Coordinates are fractional pixel positions.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(PixelLineFigure), "line")]
[JsonDerivedType(typeof(PixelCircleFigure), "circle")]
[JsonDerivedType(typeof(PixelEllipseFigure), "ellipse")]
[JsonDerivedType(typeof(PixelFreeContourFigure), "freeContour")]
[JsonDerivedType(typeof(PixelRectangleFigure), "rectangle")]
[JsonDerivedType(typeof(PixelPolylineFigure), "polyline")]
public abstract record PixelMeasurementFigure(Guid Id);

public readonly record struct PixelPoint(double X, double Y);

public sealed record PixelScaleBarSnapshot(bool Visible, double? PixelX, double? PixelY, double LengthMicrometers);

public sealed record PixelLineFigure(
    Guid Id, double StartX, double StartY, double EndX, double EndY, double DistanceMicrometers)
    : PixelMeasurementFigure(Id);

public sealed record PixelCircleFigure(
    Guid Id, double CenterX, double CenterY, double RadiusPixels, double RadiusMicrometers)
    : PixelMeasurementFigure(Id);

public sealed record PixelEllipseFigure(
    Guid Id, double CenterX, double CenterY, double SemiAxis1Pixels, double SemiAxis2Pixels,
    double AngleRadians, double SemiAxis1Micrometers, double SemiAxis2Micrometers)
    : PixelMeasurementFigure(Id);

public sealed record PixelFreeContourFigure(
    Guid Id, PixelPoint[] Vertices, double AreaMicrometersSquared)
    : PixelMeasurementFigure(Id);

public sealed record PixelRectangleFigure(
    Guid Id, double CenterX, double CenterY, double HalfWidthPixels, double HalfHeightPixels,
    double AngleRadians, double WidthMicrometers, double HeightMicrometers)
    : PixelMeasurementFigure(Id);

public sealed record PixelPolylineFigure(
    Guid Id, PixelPoint[] Vertices, double LengthMicrometers)
    : PixelMeasurementFigure(Id);
