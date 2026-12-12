using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MicroLab.Measurement;
using DomainFreeContourMeasurement = MicroLab.Measurement.FreeContourMeasurement;

namespace MicroLab.Wpf;

/// <summary>Отрисовка, hit-test, построение и пересчёт замкнутого контура.</summary>
public sealed class FreeContourMeasurementTool : IMeasurementTool
{
    private const double HitTolerance = 9;
    private const double NodeHitRadius = 11;
    private readonly List<Point> _pendingPoints = [];
    private string? _constructionError;
    private int _draggedNodeIndex = -1;

    public bool IsDraggingNode => _draggedNodeIndex >= 0;
    public Guid? DraggedMeasurementId { get; private set; }

    public void BeginNodeDrag(Guid measurementId, DomainFreeContourMeasurement contour, int nodeIndex)
    {
        if (nodeIndex < 0 || nodeIndex >= contour.Vertices.Length)
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        _draggedNodeIndex = nodeIndex;
        DraggedMeasurementId = measurementId;
    }

    /// <summary>Начинает перетаскивание для вызывающего кода без явной передачи ID.</summary>
    public void BeginNodeDrag(DomainFreeContourMeasurement contour, int nodeIndex) =>
        BeginNodeDrag(contour.Id, contour, nodeIndex);

    public DomainFreeContourMeasurement? UpdateNodeDrag(DomainFreeContourMeasurement contour,
        Point movingImage, double imageWidth, double imageHeight, double micrometersPerPixel) =>
        _draggedNodeIndex < 0 ? null : UpdateDraggedMeasurement(contour, _draggedNodeIndex,
            movingImage, imageWidth, imageHeight, micrometersPerPixel);

    public void CancelNodeDrag()
    {
        _draggedNodeIndex = -1;
        DraggedMeasurementId = null;
    }

    public Type MeasurementType => typeof(DomainFreeContourMeasurement);
    public int PendingPointCount => _pendingPoints.Count;
    public string? ConstructionError => _constructionError;

    public void ClearConstruction()
    {
        _pendingPoints.Clear();
        _constructionError = null;
    }

    public void AddConstructionPoint(Point point)
    {
        _constructionError = null;
        _pendingPoints.Add(point);
    }

    public bool TryCompleteConstruction(Guid id, double imageWidth, double imageHeight,
        double micrometersPerPixel, out DomainFreeContourMeasurement? measurement)
    {
        measurement = null;
        if (_pendingPoints.Count < 3)
        {
            _pendingPoints.Clear();
            _constructionError = "Для контура нужно не менее трёх точек.";
            return false;
        }

        Point[] points = _pendingPoints.ToArray();
        _pendingPoints.Clear();
        if (!TryCreateMeasurement(id, points, imageWidth, imageHeight,
            micrometersPerPixel, out measurement) || measurement is null)
        {
            _constructionError = "Контур должен быть замкнутым, простым и иметь ненулевую площадь.";
            return false;
        }
        _constructionError = null;
        return true;
    }

    public void DrawPending(DrawingContext drawingContext, MeasurementToolContext context)
    {
        if (_pendingPoints.Count == 0) return;
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(64, 196, 255)), 2.2);
        Point[] viewPoints = _pendingPoints.Select(context.ImageToView).ToArray();
        for (int i = 1; i < viewPoints.Length; i++)
            drawingContext.DrawLine(pen, viewPoints[i - 1], viewPoints[i]);
        for (int i = 0; i < viewPoints.Length; i++)
            DrawConstructionPoint(drawingContext, viewPoints[i], i + 1, context.PixelsPerDip);
        context.DrawLabel(drawingContext,
            "ЛКМ — добавить узел; ПКМ — замкнуть контур", new Point(10, 70));
    }

    /// <summary>Проверяет простой многоугольник и создаёт измеренную модель контура.</summary>
    public bool TryCreateMeasurement(Guid id, IReadOnlyList<Point> points, double imageWidth,
        double imageHeight, double micrometersPerPixel, out DomainFreeContourMeasurement? measurement)
    {
        measurement = null;
        if (imageWidth <= 0 || imageHeight <= 0) return false;
        MeasurementPoint[] measurementPoints = points.Select(ToMeasurementPoint).ToArray();
        if (!MeasurementGeometry.TryCalculateSimplePolygonArea(measurementPoints, out double areaPixels))
            return false;
        MeasurementPoint[] normalized = points.Select(point =>
            new MeasurementPoint(point.X / imageWidth, point.Y / imageHeight)).ToArray();
        measurement = new DomainFreeContourMeasurement(id, normalized,
            areaPixels * micrometersPerPixel * micrometersPerPixel);
        return true;
    }

    /// <summary>Перемещает один узел, сохраняя только простой невырожденный контур.</summary>
    public DomainFreeContourMeasurement? UpdateDraggedMeasurement(DomainFreeContourMeasurement contour,
        int nodeIndex, Point movingImage, double imageWidth, double imageHeight,
        double micrometersPerPixel)
    {
        if (nodeIndex < 0 || nodeIndex >= contour.Vertices.Length) return null;
        Point[] points = contour.Vertices.Select(point =>
            new Point(point.X * imageWidth, point.Y * imageHeight)).ToArray();
        points[nodeIndex] = movingImage;
        MeasurementPoint[] measurementPoints = points.Select(ToMeasurementPoint).ToArray();
        if (!MeasurementGeometry.TryCalculateSimplePolygonArea(measurementPoints, out double areaPixels))
            return null;
        MeasurementPoint[] normalized = points.Select(point =>
            new MeasurementPoint(point.X / imageWidth, point.Y / imageHeight)).ToArray();
        return contour with
        {
            Vertices = normalized,
            AreaMicrometersSquared = areaPixels * micrometersPerPixel * micrometersPerPixel,
        };
    }

    private static MeasurementPoint ToMeasurementPoint(Point point) => new(point.X, point.Y);

    public void Draw(DrawingContext drawingContext, IMeasurementFigure measurement,
        MeasurementToolContext context, bool selected)
    {
        if (measurement is not DomainFreeContourMeasurement contour)
            throw new ArgumentException("FreeContourMeasurementTool принимает только замкнутый контур.", nameof(measurement));

        Point[] points = GetViewPoints(contour, context);
        if (points.Length >= 3)
        {
            var geometry = new StreamGeometry();
            using (var geometryContext = geometry.Open())
            {
                geometryContext.BeginFigure(points[0], isFilled: true, isClosed: true);
                geometryContext.PolyLineTo(points.Skip(1).ToArray(), isStroked: true, isSmoothJoin: false);
            }
            geometry.Freeze();
            Color color = selected ? Color.FromRgb(64, 196, 255) : context.LineColor;
            var pen = new Pen(new SolidColorBrush(color), 2.2);
            var fill = new SolidColorBrush(Color.FromArgb(24, color.R, color.G, color.B));
            drawingContext.DrawGeometry(fill, pen, geometry);

            Point labelAnchor = new(points.Average(point => point.X) + 8,
                points.Average(point => point.Y) - 10);
            context.DrawLabel(drawingContext,
                $"S = {context.FormatMeasurement(contour.AreaMicrometersSquared)} мкм²", labelAnchor);
        }

        if (selected) DrawNodes(drawingContext, points, context.PixelsPerDip);
    }

    public bool HitTest(IMeasurementFigure measurement, Point viewPoint, MeasurementToolContext context)
    {
        if (measurement is not DomainFreeContourMeasurement contour || contour.Vertices.Length < 3)
            return false;
        Point[] points = GetViewPoints(contour, context);
        for (int i = 0; i < points.Length; i++)
        {
            Point start = points[i];
            Point end = points[(i + 1) % points.Length];
            Vector segment = end - start;
            double lengthSquared = segment.LengthSquared;
            double t = lengthSquared <= 0 ? 0 : Math.Clamp(
                Vector.Multiply(viewPoint - start, segment) / lengthSquared, 0, 1);
            if ((viewPoint - (start + t * segment)).Length <= HitTolerance) return true;
        }
        return IsPointInsidePolygon(viewPoint, points);
    }

    public int? HitTestHandle(IMeasurementFigure measurement, Point viewPoint, MeasurementToolContext context)
    {
        if (measurement is not DomainFreeContourMeasurement contour) return null;
        Point[] points = GetViewPoints(contour, context);
        for (int i = 0; i < points.Length; i++)
            if ((viewPoint - points[i]).Length <= NodeHitRadius) return i;
        return null;
    }

    private static Point[] GetViewPoints(DomainFreeContourMeasurement contour, MeasurementToolContext context) =>
        contour.Vertices.Select(point => context.ImageToView(new Point(
            point.X * context.ImageWidth, point.Y * context.ImageHeight))).ToArray();

    private static bool IsPointInsidePolygon(Point point, IReadOnlyList<Point> vertices)
    {
        bool inside = false;
        for (int i = 0, j = vertices.Count - 1; i < vertices.Count; j = i++)
        {
            Point a = vertices[i];
            Point b = vertices[j];
            bool crosses = (a.Y > point.Y) != (b.Y > point.Y) &&
                point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X;
            if (crosses) inside = !inside;
        }
        return inside;
    }

    private static void DrawConstructionPoint(DrawingContext context, Point point,
        int number, double pixelsPerDip)
    {
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        context.DrawEllipse(new SolidColorBrush(Color.FromRgb(64, 196, 255)), outline, point, 6, 6);
        var text = new FormattedText(number.ToString(CultureInfo.CurrentCulture), CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, Brushes.Black, pixelsPerDip);
        context.DrawText(text, new Point(point.X + 8, point.Y - 8));
    }

    private static void DrawNodes(DrawingContext context, IReadOnlyList<Point> points, double pixelsPerDip)
    {
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        for (int i = 0; i < points.Count; i++)
        {
            Point point = points[i];
            context.DrawEllipse(Brushes.White, outline, point, 6.5, 6.5);
            var number = new FormattedText((i + 1).ToString(CultureInfo.CurrentCulture),
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10,
                Brushes.White, pixelsPerDip);
            context.DrawText(number, new Point(point.X + 8, point.Y + 3));
        }
    }
}
