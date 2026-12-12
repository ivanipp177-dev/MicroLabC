using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MicroLab.Measurement;
using DomainCircleMeasurement = MicroLab.Measurement.CircleMeasurement;

namespace MicroLab.Wpf;

/// <summary>Отрисовка, hit-test, построение и пересчёт геометрии окружности.</summary>
public sealed class CircleMeasurementTool : IMeasurementTool
{
    private const double HitTolerance = 9;
    private const double HandleHitRadius = 11;
    private readonly List<Point> _pendingPoints = [];
    private string? _constructionError;
    private int? _dragHandleIndex;
    private Point _dragAnchorImage;
    private Point _dragOriginalCenter;
    private double _dragOriginalRadius;

    public int PendingPointCount => _pendingPoints.Count;
    public string? ConstructionError => _constructionError;
    public bool IsDraggingHandle => _dragHandleIndex is not null;
    public Guid? DraggedMeasurementId { get; private set; }

    public void BeginHandleDrag(Guid measurementId, DomainCircleMeasurement circle, int handleIndex,
        Point dragAnchorImage, double imageWidth, double imageHeight)
    {
        if (handleIndex is < TopHandle or > CenterHandle)
            throw new ArgumentOutOfRangeException(nameof(handleIndex));
        _dragHandleIndex = handleIndex;
        _dragAnchorImage = dragAnchorImage;
        _dragOriginalCenter = new Point(circle.CenterX * imageWidth, circle.CenterY * imageHeight);
        _dragOriginalRadius = circle.RadiusFraction * imageWidth;
        DraggedMeasurementId = measurementId;
    }

    /// <summary>Обратная совместимость с вызывающим кодом без явного ID модели.</summary>
    public void BeginHandleDrag(DomainCircleMeasurement circle, int handleIndex,
        Point dragAnchorImage, double imageWidth, double imageHeight) =>
        BeginHandleDrag(circle.Id, circle, handleIndex, dragAnchorImage, imageWidth, imageHeight);

    public DomainCircleMeasurement UpdateHandleDrag(DomainCircleMeasurement circle,
        Point movingImage, double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        if (_dragHandleIndex is not { } handleIndex) return circle;
        return UpdateDraggedMeasurement(circle, handleIndex, _dragAnchorImage, _dragOriginalCenter,
            _dragOriginalRadius, movingImage, imageWidth, imageHeight, micrometersPerPixel);
    }

    public void CancelHandleDrag()
    {
        _dragHandleIndex = null;
        _dragAnchorImage = default;
        _dragOriginalCenter = default;
        _dragOriginalRadius = 0;
        DraggedMeasurementId = null;
    }

    public void ClearConstruction()
    {
        _pendingPoints.Clear();
        _constructionError = null;
    }

    public DomainCircleMeasurement? AddConstructionPoint(Guid id, Point point,
        double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        _constructionError = null;
        _pendingPoints.Add(point);
        if (_pendingPoints.Count < 3) return null;
        Point[] points = _pendingPoints.ToArray();
        _pendingPoints.Clear();
        if (!TryCreateMeasurement(id, points, imageWidth, imageHeight,
            micrometersPerPixel, out DomainCircleMeasurement? circle) || circle is null)
        {
            _constructionError = "Три точки окружности не должны лежать на одной прямой.";
            return null;
        }
        return circle;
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

    // HitTestHandle order: Top, Right, Bottom, Left, Center.
    private const int TopHandle = 0;
    private const int RightHandle = 1;
    private const int BottomHandle = 2;
    private const int LeftHandle = 3;
    private const int CenterHandle = 4;

    public Type MeasurementType => typeof(DomainCircleMeasurement);

    /// <summary>Вычисляет окружность по трём точкам и создаёт нормализованную модель.</summary>
    public bool TryCreateMeasurement(Guid id, IReadOnlyList<Point> points, double imageWidth,
        double imageHeight, double micrometersPerPixel, out DomainCircleMeasurement? measurement)
    {
        measurement = null;
        if (points.Count != 3 || imageWidth <= 0 || imageHeight <= 0) return false;
        if (!MeasurementGeometry.TryCircumcircle(ToMeasurementPoint(points[0]),
            ToMeasurementPoint(points[1]), ToMeasurementPoint(points[2]),
            out MeasurementPoint center, out double radius)) return false;

        measurement = new DomainCircleMeasurement(id,
            center.X / imageWidth, center.Y / imageHeight,
            radius / imageWidth, radius * micrometersPerPixel);
        return true;
    }

    private static MeasurementPoint ToMeasurementPoint(Point point) => new(point.X, point.Y);

    /// <summary>Пересчитывает окружность при перемещении радиусного либо центрального маркера.</summary>
    public DomainCircleMeasurement UpdateDraggedMeasurement(DomainCircleMeasurement circle,
        int handleIndex, Point dragAnchorImage, Point originalCenter, double originalRadius,
        Point movingImage, double imageWidth, double imageHeight, double micrometersPerPixel)
    {
        Point center = originalCenter;
        double radius = originalRadius;
        if (handleIndex == CenterHandle)
        {
            Vector delta = movingImage - dragAnchorImage;
            center = new Point(Math.Clamp(originalCenter.X + delta.X, 0, imageWidth),
                Math.Clamp(originalCenter.Y + delta.Y, 0, imageHeight));
        }
        else if (handleIndex is >= TopHandle and <= LeftHandle)
            radius = Math.Max(1, (movingImage - originalCenter).Length);
        else throw new ArgumentOutOfRangeException(nameof(handleIndex));

        return circle with
        {
            CenterX = center.X / imageWidth,
            CenterY = center.Y / imageHeight,
            RadiusFraction = radius / imageWidth,
            RadiusMicrometers = radius * micrometersPerPixel,
        };
    }

    public void Draw(DrawingContext drawingContext, IMeasurementFigure measurement,
        MeasurementToolContext context, bool selected)
    {
        if (measurement is not DomainCircleMeasurement circle)
            throw new ArgumentException("CircleMeasurementTool принимает только окружность.", nameof(measurement));

        Point center = context.ImageToView(new Point(circle.CenterX * context.ImageWidth,
            circle.CenterY * context.ImageHeight));
        double radius = circle.RadiusFraction * context.ImageWidth * context.ViewScale;
        Color color = selected ? Color.FromRgb(64, 196, 255) : context.LineColor;
        drawingContext.DrawEllipse(null, new Pen(new SolidColorBrush(color), 2.2), center, radius, radius);
        context.DrawLabel(drawingContext,
            $"R = {context.FormatMeasurement(circle.RadiusMicrometers)} мкм",
            new Point(center.X + radius + 8, center.Y - 10));
        if (selected) DrawHandles(drawingContext, center, radius);
    }

    public bool HitTest(IMeasurementFigure measurement, Point viewPoint, MeasurementToolContext context)
    {
        if (measurement is not DomainCircleMeasurement circle) return false;
        GetScreenGeometry(circle, context, out Point center, out double radius);
        return Math.Abs((viewPoint - center).Length - radius) <= HitTolerance;
    }

    public int? HitTestHandle(IMeasurementFigure measurement, Point viewPoint, MeasurementToolContext context)
    {
        if (measurement is not DomainCircleMeasurement circle) return null;
        GetScreenGeometry(circle, context, out Point center, out double radius);
        if ((viewPoint - center).Length <= HandleHitRadius) return CenterHandle;
        if ((viewPoint - new Point(center.X, center.Y - radius)).Length <= HandleHitRadius) return TopHandle;
        if ((viewPoint - new Point(center.X + radius, center.Y)).Length <= HandleHitRadius) return RightHandle;
        if ((viewPoint - new Point(center.X, center.Y + radius)).Length <= HandleHitRadius) return BottomHandle;
        if ((viewPoint - new Point(center.X - radius, center.Y)).Length <= HandleHitRadius) return LeftHandle;
        return null;
    }

    private static void GetScreenGeometry(DomainCircleMeasurement circle, MeasurementToolContext context,
        out Point center, out double radius)
    {
        center = context.ImageToView(new Point(circle.CenterX * context.ImageWidth,
            circle.CenterY * context.ImageHeight));
        radius = circle.RadiusFraction * context.ImageWidth * context.ViewScale;
    }

    private static void DrawHandles(DrawingContext context, Point center, double radius)
    {
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        Brush fill = Brushes.White;
        context.DrawEllipse(fill, outline, new Point(center.X, center.Y - radius), 6.5, 6.5);
        context.DrawEllipse(fill, outline, new Point(center.X + radius, center.Y), 6.5, 6.5);
        context.DrawEllipse(fill, outline, new Point(center.X, center.Y + radius), 6.5, 6.5);
        context.DrawEllipse(fill, outline, new Point(center.X - radius, center.Y), 6.5, 6.5);
        context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 145, 0)), outline, center, 5.5, 5.5);
    }
}
