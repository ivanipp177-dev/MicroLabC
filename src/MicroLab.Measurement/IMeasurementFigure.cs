using System.Text.Json.Serialization;

namespace MicroLab.Measurement;

/// <summary>Общий контракт измерительной фигуры, хранимой в документе изображения.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(LineMeasurement), "line")]
[JsonDerivedType(typeof(CircleMeasurement), "circle")]
[JsonDerivedType(typeof(EllipseMeasurement), "ellipse")]
[JsonDerivedType(typeof(FreeContourMeasurement), "freeContour")]
[JsonDerivedType(typeof(RectangleMeasurement), "rectangle")]
[JsonDerivedType(typeof(PolylineMeasurement), "polyline")]
public interface IMeasurementFigure
{
    Guid Id { get; }
}
