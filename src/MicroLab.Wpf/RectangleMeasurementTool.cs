using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MicroLab.Measurement;
using DomainRectangleMeasurement = MicroLab.Measurement.RectangleMeasurement;

namespace MicroLab.Wpf;

/// <summary>Отрисовка, hit-test, построение и пересчёт прямоугольного измерения.</summary>
public sealed class RectangleMeasurementTool : IMeasurementTool
{
    private const double HitTolerance = 9;
    private const double HandleHitRadius = 11;
    private Point? _pendingFirstPoint;
    private string? _constructionError;
    private int? _dragHandleIndex;
    private Point _dragAnchorImage;
    private Point _dragOriginalCenter;
    private double _dragOriginalHalfWidth;
    private double _dragOriginalHalfHeight;
    private double _dragOriginalAngle;

    public string? ConstructionError => _constructionError;
    public bool IsDraggingHandle => _dragHandleIndex is not null;
    public Guid? DraggedMeasurementId { get; private set; }

    public void BeginHandleDrag(Guid measurementId, DomainRectangleMeasurement rectangle, int handleIndex,
        Point dragAnchorImage, double imageWidth, double imageHeight)
    {
        if (handleIndex is < Axis1PositiveHandle or > CenterHandle)
            throw new ArgumentOutOfRangeException(nameof(handleIndex));
        _dragHandleIndex = handleIndex;
        _dragAnchorImage = dragAnchorImage;
        _dragOriginalCenter = new Point(rectangle.CenterX * imageWidth, rectangle.CenterY * imageHeight);
        _dragOriginalHalfWidth = rectangle.HalfWidthFraction * imageWidth;
        _dragOriginalHalfHeight = rectangle.HalfHeightFraction * imageWidth;
        _dragOriginalAngle = rectangle.AngleRadians;
        DraggedMeasurementId = measurementId;
    }

    public DomainRectangleMeasurement UpdateHandleDrag(DomainRectangleMeasurement rectangle,
        Point movingImage, double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        if (_dragHandleIndex is not { } handleIndex) return rectangle;
        return UpdateDraggedMeasurement(rectangle, handleIndex, _dragAnchorImage, _dragOriginalCenter,
            _dragOriginalHalfWidth, _dragOriginalHalfHeight, _dragOriginalAngle, movingImage,
            imageWidth, imageHeight, micrometersPerPixel);
    }

    public void CancelHandleDrag()
    {
        _dragHandleIndex = null;
        _dragAnchorImage = default;
        _dragOriginalCenter = default;
        _dragOriginalHalfWidth = 0;
        _dragOriginalHalfHeight = 0;
        _dragOriginalAngle = 0;
        DraggedMeasurementId = null;
    }

    public void ClearConstruction()
    {
        _pendingFirstPoint = null;
        _constructionError = null;
    }

    public DomainRectangleMeasurement? AddConstructionPoint(Guid id, Point point,
        double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        _constructionError = null;
        if (_pendingFirstPoint is not { } first)
        {
            _pendingFirstPoint = point;
            return null;
        }

        _pendingFirstPoint = null;
        DomainRectangleMeasurement? rectangle = CreateMeasurement(id, first, point,
            imageWidth, imageHeight, micrometersPerPixel);
        if (rectangle is null)
            _constructionError = "Диагональные точки должны задавать ненулевую ширину и высоту.";
        return rectangle;
    }

    public void DrawPending(DrawingContext drawingContext, MeasurementToolContext context)
    {
        if (_pendingFirstPoint is not { } imagePoint) return;
        Point point = context.ImageToView(imagePoint);
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        drawingContext.DrawEllipse(new SolidColorBrush(Color.FromRgb(64, 196, 255)), outline, point, 6, 6);
        var text = new FormattedText("1", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 10, Brushes.Black, context.PixelsPerDip);
        drawingContext.DrawText(text, new Point(point.X + 8, point.Y - 8));
        context.DrawLabel(drawingContext, "ЛКМ — вторая диагональная точка", new Point(10, 90));
    }

    // HitTestHandle order: Axis1Positive, Axis1Negative, Axis2Positive, Axis2Negative, Center.
    private const int Axis1PositiveHandle = 0;
    private const int Axis1NegativeHandle = 1;
    private const int Axis2PositiveHandle = 2;
    private const int Axis2NegativeHandle = 3;
    private const int CenterHandle = 4;

    public Type MeasurementType => typeof(DomainRectangleMeasurement);

    /// <summary>Создаёт прямоугольник с нулевым углом по двум диагональным точкам.</summary>
    public DomainRectangleMeasurement? CreateMeasurement(Guid id, Point first, Point second,
        double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        double width = Math.Abs(second.X - first.X);
        double height = Math.Abs(second.Y - first.Y);
        if (width < 1 || height < 1 || imageWidth <= 0 || imageHeight <= 0) return null;
        double centerX = (first.X + second.X) / 2;
        double centerY = (first.Y + second.Y) / 2;
        return new DomainRectangleMeasurement(id, centerX / imageWidth, centerY / imageHeight,
            width / (2 * imageWidth), height / (2 * imageWidth), 0,
            width * micrometersPerPixel, height * micrometersPerPixel);
    }

    /// <summary>Пересчитывает размеры/поворот либо перемещает фигуру по маркеру.</summary>
    public DomainRectangleMeasurement UpdateDraggedMeasurement(DomainRectangleMeasurement rectangle,
        int handleIndex, Point dragAnchorImage, Point originalCenter, double originalHalfWidth,
        double originalHalfHeight, double originalAngle, Point movingImage,
        double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        Point center = originalCenter;
        double halfWidth = originalHalfWidth;
        double halfHeight = originalHalfHeight;
        double angle = originalAngle;
        if (handleIndex == CenterHandle)
        {
            Vector delta = movingImage - dragAnchorImage;
            center = new Point(Math.Clamp(originalCenter.X + delta.X, 0, imageWidth),
                Math.Clamp(originalCenter.Y + delta.Y, 0, imageHeight));
        }
        else if (handleIndex is >= Axis1PositiveHandle and <= Axis2NegativeHandle)
        {
            bool axis1Handle = handleIndex is Axis1PositiveHandle or Axis1NegativeHandle;
            bool negativeEnd = handleIndex is Axis1NegativeHandle or Axis2NegativeHandle;
            double baseAngle = originalAngle + (axis1Handle ? 0 : Math.PI / 2);
            Vector along = new(Math.Cos(baseAngle), Math.Sin(baseAngle));
            Vector perpendicular = new(-along.Y, along.X);
            Vector pointerDelta = movingImage - dragAnchorImage;
            double sign = negativeEnd ? -1 : 1;
            double parallelMotion = sign * Vector.Multiply(pointerDelta, along);
            double perpendicularMotion = sign * Vector.Multiply(pointerDelta, perpendicular);
            double oldHalfSize = axis1Handle ? originalHalfWidth : originalHalfHeight;
            double newHalfSize = Math.Max(0.5, oldHalfSize + parallelMotion);
            angle = originalAngle + Math.Atan2(perpendicularMotion, newHalfSize);
            if (axis1Handle) halfWidth = newHalfSize;
            else halfHeight = newHalfSize;
        }
        else throw new ArgumentOutOfRangeException(nameof(handleIndex));

        return rectangle with
        {
            CenterX = center.X / imageWidth,
            CenterY = center.Y / imageHeight,
            HalfWidthFraction = halfWidth / imageWidth,
            HalfHeightFraction = halfHeight / imageWidth,
            AngleRadians = angle,
            WidthMicrometers = 2 * halfWidth * micrometersPerPixel,
            HeightMicrometers = 2 * halfHeight * micrometersPerPixel,
        };
    }

    public void Draw(DrawingContext drawingContext, IMeasurementFigure measurement,
        MeasurementToolContext context, bool selected)
    {
        if (measurement is not DomainRectangleMeasurement rectangle)
            throw new ArgumentException("RectangleMeasurementTool принимает только прямоугольник.", nameof(measurement));

        Point center = context.ImageToView(new Point(rectangle.CenterX * context.ImageWidth,
            rectangle.CenterY * context.ImageHeight));
        double halfWidth = rectangle.HalfWidthFraction * context.ImageWidth;
        double halfHeight = rectangle.HalfHeightFraction * context.ImageWidth;
        var transform = new MatrixTransform(new Matrix(
            Math.Cos(rectangle.AngleRadians) * context.ViewScale,
            Math.Sin(rectangle.AngleRadians) * context.ViewScale,
            -Math.Sin(rectangle.AngleRadians) * context.ViewScale,
            Math.Cos(rectangle.AngleRadians) * context.ViewScale,
            center.X, center.Y));
        drawingContext.PushTransform(transform);
        Color color = selected ? Color.FromRgb(64, 196, 255) : context.LineColor;
        drawingContext.DrawRectangle(new SolidColorBrush(Color.FromArgb(22, color.R, color.G, color.B)),
            new Pen(new SolidColorBrush(color), 2.2),
            new Rect(-halfWidth, -halfHeight, halfWidth * 2, halfHeight * 2));
        drawingContext.Pop();

        string label = $"{context.FormatMeasurement(rectangle.WidthMicrometers)} × {context.FormatMeasurement(rectangle.HeightMicrometers)} мкм";
        Point labelAnchor = new(center.X + Math.Cos(rectangle.AngleRadians) * halfWidth * context.ViewScale + 8,
            center.Y + Math.Sin(rectangle.AngleRadians) * halfWidth * context.ViewScale - 10);
        context.DrawLabel(drawingContext, label, labelAnchor);
        if (selected) DrawHandles(drawingContext, center, halfWidth * context.ViewScale,
            halfHeight * context.ViewScale, rectangle.AngleRadians);
    }

    public bool HitTest(IMeasurementFigure measurement, Point viewPoint, MeasurementToolContext context)
    {
        if (measurement is not DomainRectangleMeasurement rectangle) return false;
        GetGeometry(rectangle, context, out Point center, out double halfWidth, out double halfHeight);
        Vector delta = viewPoint - center;
        double cosine = Math.Cos(rectangle.AngleRadians);
        double sine = Math.Sin(rectangle.AngleRadians);
        double localX = delta.X * cosine + delta.Y * sine;
        double localY = -delta.X * sine + delta.Y * cosine;
        // Preserve the previous behavior: the entire rectangle interior is selectable, with a small outside tolerance.
        return Math.Abs(localX) <= halfWidth + HitTolerance &&
               Math.Abs(localY) <= halfHeight + HitTolerance;
    }

    public int? HitTestHandle(IMeasurementFigure measurement, Point viewPoint, MeasurementToolContext context)
    {
        if (measurement is not DomainRectangleMeasurement rectangle) return null;
        GetGeometry(rectangle, context, out Point center, out double halfWidth, out double halfHeight);
        double cosine = Math.Cos(rectangle.AngleRadians);
        double sine = Math.Sin(rectangle.AngleRadians);
        Point axis1Positive = new(center.X + cosine * halfWidth, center.Y + sine * halfWidth);
        Point axis1Negative = new(center.X - cosine * halfWidth, center.Y - sine * halfWidth);
        Point axis2Positive = new(center.X - sine * halfHeight, center.Y + cosine * halfHeight);
        Point axis2Negative = new(center.X + sine * halfHeight, center.Y - cosine * halfHeight);
        if ((viewPoint - axis1Positive).Length <= HandleHitRadius) return Axis1PositiveHandle;
        if ((viewPoint - axis1Negative).Length <= HandleHitRadius) return Axis1NegativeHandle;
        if ((viewPoint - axis2Positive).Length <= HandleHitRadius) return Axis2PositiveHandle;
        if ((viewPoint - axis2Negative).Length <= HandleHitRadius) return Axis2NegativeHandle;
        if ((viewPoint - center).Length <= HandleHitRadius) return CenterHandle;
        return null;
    }

    private static void GetGeometry(DomainRectangleMeasurement rectangle, MeasurementToolContext context,
        out Point center, out double halfWidth, out double halfHeight)
    {
        center = context.ImageToView(new Point(rectangle.CenterX * context.ImageWidth,
            rectangle.CenterY * context.ImageHeight));
        halfWidth = rectangle.HalfWidthFraction * context.ImageWidth * context.ViewScale;
        halfHeight = rectangle.HalfHeightFraction * context.ImageWidth * context.ViewScale;
    }

    private static void DrawHandles(DrawingContext context, Point center,
        double halfWidth, double halfHeight, double angle)
    {
        double cosine = Math.Cos(angle);
        double sine = Math.Sin(angle);
        Point axis1Positive = new(center.X + cosine * halfWidth, center.Y + sine * halfWidth);
        Point axis1Negative = new(center.X - cosine * halfWidth, center.Y - sine * halfWidth);
        Point axis2Positive = new(center.X - sine * halfHeight, center.Y + cosine * halfHeight);
        Point axis2Negative = new(center.X + sine * halfHeight, center.Y - cosine * halfHeight);
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        foreach (Point point in new[] { axis1Positive, axis1Negative, axis2Positive, axis2Negative })
            context.DrawEllipse(Brushes.White, outline, point, 6.5, 6.5);
        context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 145, 0)), outline, center, 5.5, 5.5);
    }
}
