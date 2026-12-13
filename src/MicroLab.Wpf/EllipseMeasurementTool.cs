using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MicroLab.Measurement;
using DomainEllipseMeasurement = MicroLab.Measurement.EllipseMeasurement;

namespace MicroLab.Wpf;

/// <summary>Отрисовка, hit-test, построение и пересчёт геометрии эллипса.</summary>
public sealed class EllipseMeasurementTool : IMeasurementTool
{
    private const double HitTolerance = 9;
    private const double HandleHitRadius = 11;
    private readonly List<Point> _pendingPoints = [];
    private string? _constructionError;
    private int? _dragHandleIndex;
    private Point _dragAnchorImage;
    private Point _dragOriginalCenter;
    private double _dragOriginalAxis1;
    private double _dragOriginalAxis2;
    private double _dragOriginalAngle;

    public string? ConstructionError => _constructionError;
    public bool IsDraggingHandle => _dragHandleIndex is not null;
    public Guid? DraggedMeasurementId { get; private set; }

    public void BeginHandleDrag(Guid measurementId, DomainEllipseMeasurement ellipse, int handleIndex,
        Point dragAnchorImage, double imageWidth, double imageHeight)
    {
        if (handleIndex is < Axis1PositiveHandle or > CenterHandle)
            throw new ArgumentOutOfRangeException(nameof(handleIndex));
        _dragHandleIndex = handleIndex;
        _dragAnchorImage = dragAnchorImage;
        _dragOriginalCenter = new Point(ellipse.CenterX * imageWidth, ellipse.CenterY * imageHeight);
        _dragOriginalAxis1 = ellipse.SemiAxis1Fraction * imageWidth;
        _dragOriginalAxis2 = ellipse.SemiAxis2Fraction * imageWidth;
        _dragOriginalAngle = ellipse.AngleRadians;
        DraggedMeasurementId = measurementId;
    }

    public void BeginHandleDrag(DomainEllipseMeasurement ellipse, int handleIndex,
        Point dragAnchorImage, double imageWidth, double imageHeight) =>
        BeginHandleDrag(ellipse.Id, ellipse, handleIndex, dragAnchorImage, imageWidth, imageHeight);

    public DomainEllipseMeasurement UpdateHandleDrag(DomainEllipseMeasurement ellipse,
        Point movingImage, double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        if (_dragHandleIndex is not { } handleIndex) return ellipse;
        return UpdateDraggedMeasurement(ellipse, handleIndex, _dragAnchorImage, _dragOriginalCenter,
            _dragOriginalAxis1, _dragOriginalAxis2, _dragOriginalAngle, movingImage,
            imageWidth, imageHeight, micrometersPerPixel);
    }

    public void CancelHandleDrag()
    {
        _dragHandleIndex = null;
        _dragAnchorImage = default;
        _dragOriginalCenter = default;
        _dragOriginalAxis1 = 0;
        _dragOriginalAxis2 = 0;
        _dragOriginalAngle = 0;
        DraggedMeasurementId = null;
    }

    public void ClearConstruction()
    {
        _pendingPoints.Clear();
        _constructionError = null;
    }

    public DomainEllipseMeasurement? AddConstructionPoint(Guid id, Point point,
        double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        _constructionError = null;
        _pendingPoints.Add(point);
        if (_pendingPoints.Count < 5) return null;
        Point[] points = _pendingPoints.ToArray();
        _pendingPoints.Clear();
        if (!TryCreateMeasurement(id, points, imageWidth, imageHeight,
            micrometersPerPixel, out DomainEllipseMeasurement? ellipse) || ellipse is null)
        {
            _constructionError = "Эти пять точек не задают невырожденный эллипс.";
            return null;
        }
        return ellipse;
    }

    public void DrawPending(DrawingContext drawingContext, MeasurementToolContext context)
    {
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        for (int i = 0; i < _pendingPoints.Count; i++)
        {
            Point point = context.ImageToView(_pendingPoints[i]);
            drawingContext.DrawEllipse(new SolidColorBrush(Color.FromRgb(64, 196, 255)), outline, point, 6, 6);
            var text = new FormattedText((i + 1).ToString(CultureInfo.CurrentCulture),
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10,
                Brushes.Black, context.PixelsPerDip);
            drawingContext.DrawText(text, new Point(point.X + 8, point.Y - 8));
        }
    }

    // HitTestHandle order: Axis1Positive, Axis1Negative, Axis2Positive, Axis2Negative, Center.
    private const int Axis1PositiveHandle = 0;
    private const int Axis1NegativeHandle = 1;
    private const int Axis2PositiveHandle = 2;
    private const int Axis2NegativeHandle = 3;
    private const int CenterHandle = 4;

    public Type MeasurementType => typeof(DomainEllipseMeasurement);

    /// <summary>Строит нормализованную модель эллипса, проходящего через пять точек.</summary>
    public bool TryCreateMeasurement(Guid id, IReadOnlyList<Point> points, double imageWidth,
        double imageHeight, double micrometersPerPixel, out DomainEllipseMeasurement? measurement)
    {
        measurement = null;
        if (imageWidth <= 0 || imageHeight <= 0) return false;
        MeasurementPoint[] measurementPoints = points.Select(ToMeasurementPoint).ToArray();
        if (!MeasurementGeometry.TryFitEllipse(measurementPoints, out MeasurementPoint center,
            out double axis1, out double axis2, out double angle)) return false;

        measurement = new DomainEllipseMeasurement(id, center.X / imageWidth, center.Y / imageHeight,
            axis1 / imageWidth, axis2 / imageWidth, angle,
            axis1 * micrometersPerPixel, axis2 * micrometersPerPixel);
        return true;
    }

    /// <summary>Пересчитывает модель при перетаскивании центра или ручки полуоси.</summary>
    public DomainEllipseMeasurement UpdateDraggedMeasurement(DomainEllipseMeasurement ellipse,
        int handleIndex, Point dragAnchorImage, Point originalCenter, double originalAxis1,
        double originalAxis2, double originalAngle, Point movingImage,
        double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        Point center = originalCenter;
        double axis1 = originalAxis1;
        double axis2 = originalAxis2;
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
            double directionSign = negativeEnd ? -1 : 1;
            double parallelMotion = directionSign * Vector.Multiply(pointerDelta, along);
            double perpendicularMotion = directionSign * Vector.Multiply(pointerDelta, perpendicular);
            double oldLength = axis1Handle ? originalAxis1 : originalAxis2;
            double newLength = Math.Max(1, oldLength + parallelMotion);
            angle = originalAngle + Math.Atan2(perpendicularMotion, newLength);
            if (axis1Handle) axis1 = newLength;
            else axis2 = newLength;
        }
        else throw new ArgumentOutOfRangeException(nameof(handleIndex));

        return ellipse with
        {
            CenterX = center.X / imageWidth,
            CenterY = center.Y / imageHeight,
            SemiAxis1Fraction = axis1 / imageWidth,
            SemiAxis2Fraction = axis2 / imageWidth,
            AngleRadians = angle,
            SemiAxis1Micrometers = axis1 * micrometersPerPixel,
            SemiAxis2Micrometers = axis2 * micrometersPerPixel,
        };
    }

    private static MeasurementPoint ToMeasurementPoint(Point point) => new(point.X, point.Y);

    public void Draw(DrawingContext drawingContext, IMeasurementFigure measurement,
        MeasurementToolContext context, bool selected)
    {
        if (measurement is not DomainEllipseMeasurement ellipse)
            throw new ArgumentException("EllipseMeasurementTool принимает только эллипс.", nameof(measurement));

        Point center = context.ImageToView(new Point(ellipse.CenterX * context.ImageWidth,
            ellipse.CenterY * context.ImageHeight));
        double cosine = Math.Cos(ellipse.AngleRadians);
        double sine = Math.Sin(ellipse.AngleRadians);
        var transform = new MatrixTransform(new Matrix(
            cosine * context.ViewScale, sine * context.ViewScale,
            -sine * context.ViewScale, cosine * context.ViewScale,
            center.X, center.Y));
        drawingContext.PushTransform(transform);
        Color color = selected ? Color.FromRgb(64, 196, 255) : context.LineColor;
        drawingContext.DrawEllipse(null, new Pen(new SolidColorBrush(color), 2.2), new Point(0, 0),
            ellipse.SemiAxis1Fraction * context.ImageWidth,
            ellipse.SemiAxis2Fraction * context.ImageWidth);
        drawingContext.Pop();

        Point labelAnchor = new(center.X + Math.Cos(ellipse.AngleRadians) * ellipse.SemiAxis1Fraction * context.ImageWidth * context.ViewScale + 8,
            center.Y + Math.Sin(ellipse.AngleRadians) * ellipse.SemiAxis1Fraction * context.ImageWidth * context.ViewScale - 10);
        context.DrawLabel(drawingContext,
            $"a = {context.FormatMeasurement(ellipse.SemiAxis1Micrometers)} мкм; b = {context.FormatMeasurement(ellipse.SemiAxis2Micrometers)} мкм",
            labelAnchor);
        if (selected) DrawHandles(drawingContext, center, ellipse, context);
    }

    public bool HitTest(IMeasurementFigure measurement, Point viewPoint, MeasurementToolContext context)
    {
        if (measurement is not DomainEllipseMeasurement ellipse) return false;
        GetGeometry(ellipse, context, out Point center, out double axis1, out double axis2);
        double cosine = Math.Cos(ellipse.AngleRadians);
        double sine = Math.Sin(ellipse.AngleRadians);
        Vector delta = viewPoint - center;
        double localX = delta.X * cosine + delta.Y * sine;
        double localY = -delta.X * sine + delta.Y * cosine;
        double normalized = Math.Sqrt(localX * localX / (axis1 * axis1) + localY * localY / (axis2 * axis2));
        double tolerance = HitTolerance / Math.Max(1, Math.Min(axis1, axis2));
        return Math.Abs(normalized - 1) <= tolerance;
    }

    public int? HitTestHandle(IMeasurementFigure measurement, Point viewPoint, MeasurementToolContext context)
    {
        if (measurement is not DomainEllipseMeasurement ellipse) return null;
        GetGeometry(ellipse, context, out Point center, out double axis1, out double axis2);
        double cosine = Math.Cos(ellipse.AngleRadians);
        double sine = Math.Sin(ellipse.AngleRadians);
        Point axis1Positive = new(center.X + cosine * axis1, center.Y + sine * axis1);
        Point axis1Negative = new(center.X - cosine * axis1, center.Y - sine * axis1);
        Point axis2Positive = new(center.X - sine * axis2, center.Y + cosine * axis2);
        Point axis2Negative = new(center.X + sine * axis2, center.Y - cosine * axis2);
        if ((viewPoint - axis1Positive).Length <= HandleHitRadius) return Axis1PositiveHandle;
        if ((viewPoint - axis1Negative).Length <= HandleHitRadius) return Axis1NegativeHandle;
        if ((viewPoint - axis2Positive).Length <= HandleHitRadius) return Axis2PositiveHandle;
        if ((viewPoint - axis2Negative).Length <= HandleHitRadius) return Axis2NegativeHandle;
        if ((viewPoint - center).Length <= HandleHitRadius) return CenterHandle;
        return null;
    }

    private static void GetGeometry(DomainEllipseMeasurement ellipse, MeasurementToolContext context,
        out Point center, out double axis1, out double axis2)
    {
        center = context.ImageToView(new Point(ellipse.CenterX * context.ImageWidth,
            ellipse.CenterY * context.ImageHeight));
        axis1 = ellipse.SemiAxis1Fraction * context.ImageWidth * context.ViewScale;
        axis2 = ellipse.SemiAxis2Fraction * context.ImageWidth * context.ViewScale;
    }

    private static void DrawHandles(DrawingContext context, Point center,
        DomainEllipseMeasurement ellipse, MeasurementToolContext toolContext)
    {
        double axis1 = ellipse.SemiAxis1Fraction * toolContext.ImageWidth * toolContext.ViewScale;
        double axis2 = ellipse.SemiAxis2Fraction * toolContext.ImageWidth * toolContext.ViewScale;
        double cosine = Math.Cos(ellipse.AngleRadians);
        double sine = Math.Sin(ellipse.AngleRadians);
        Point axis1Positive = new(center.X + cosine * axis1, center.Y + sine * axis1);
        Point axis1Negative = new(center.X - cosine * axis1, center.Y - sine * axis1);
        Point axis2Positive = new(center.X - sine * axis2, center.Y + cosine * axis2);
        Point axis2Negative = new(center.X + sine * axis2, center.Y - cosine * axis2);
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        foreach (Point point in new[] { axis1Positive, axis1Negative, axis2Positive, axis2Negative })
            context.DrawEllipse(Brushes.White, outline, point, 6.5, 6.5);
        context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 145, 0)), outline, center, 5.5, 5.5);
    }
}
