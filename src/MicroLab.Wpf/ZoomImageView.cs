using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MicroLab.Wpf;

/// <summary>Показывает изображение по размеру области просмотра; колесо меняет масштаб вокруг курсора.</summary>
public sealed class ZoomImageView : Border
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(ImageSource), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).SetSource((ImageSource?)e.NewValue)));
    public static readonly DependencyProperty ZoomFactorProperty = DependencyProperty.Register(
        nameof(ZoomFactor), typeof(double), typeof(ZoomImageView),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    public static readonly DependencyProperty ViewportRectProperty = DependencyProperty.Register(
        nameof(ViewportRect), typeof(Rect), typeof(ZoomImageView),
        new FrameworkPropertyMetadata(new Rect(0, 0, 1, 1)));
    public static readonly DependencyProperty LineMeasurementsProperty = DependencyProperty.Register(
        nameof(LineMeasurements), typeof(ObservableCollection<LineMeasurement>), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).SetLineMeasurements(
            (ObservableCollection<LineMeasurement>?)e.OldValue, (ObservableCollection<LineMeasurement>?)e.NewValue)));
    public static readonly DependencyProperty IsLineMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsLineMeasurementMode), typeof(bool), typeof(ZoomImageView),
        new PropertyMetadata(false, (d, e) => ((ZoomImageView)d).UpdateMeasurementCursor()));
    public static readonly DependencyProperty MicrometersPerPixelProperty = DependencyProperty.Register(
        nameof(MicrometersPerPixel), typeof(double), typeof(ZoomImageView),
        new PropertyMetadata(0d, (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty SelectedLineIdProperty = DependencyProperty.Register(
        nameof(SelectedLineId), typeof(Guid?), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty CircleMeasurementsProperty = DependencyProperty.Register(
        nameof(CircleMeasurements), typeof(ObservableCollection<CircleMeasurement>), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).SetCircleMeasurements(
            (ObservableCollection<CircleMeasurement>?)e.OldValue, (ObservableCollection<CircleMeasurement>?)e.NewValue)));
    public static readonly DependencyProperty IsCircleMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsCircleMeasurementMode), typeof(bool), typeof(ZoomImageView),
        new PropertyMetadata(false, (d, e) => ((ZoomImageView)d).UpdateMeasurementCursor()));
    public static readonly DependencyProperty SelectedCircleIdProperty = DependencyProperty.Register(
        nameof(SelectedCircleId), typeof(Guid?), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty EllipseMeasurementsProperty = DependencyProperty.Register(
        nameof(EllipseMeasurements), typeof(ObservableCollection<EllipseMeasurement>), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).SetEllipseMeasurements(
            (ObservableCollection<EllipseMeasurement>?)e.OldValue, (ObservableCollection<EllipseMeasurement>?)e.NewValue)));
    public static readonly DependencyProperty IsEllipseMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsEllipseMeasurementMode), typeof(bool), typeof(ZoomImageView),
        new PropertyMetadata(false, (d, e) => ((ZoomImageView)d).UpdateMeasurementCursor()));
    public static readonly DependencyProperty SelectedEllipseIdProperty = DependencyProperty.Register(
        nameof(SelectedEllipseId), typeof(Guid?), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty FreeContourMeasurementsProperty = DependencyProperty.Register(
        nameof(FreeContourMeasurements), typeof(ObservableCollection<FreeContourMeasurement>), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).SetFreeContourMeasurements(
            (ObservableCollection<FreeContourMeasurement>?)e.OldValue, (ObservableCollection<FreeContourMeasurement>?)e.NewValue)));
    public static readonly DependencyProperty IsFreeContourMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsFreeContourMeasurementMode), typeof(bool), typeof(ZoomImageView),
        new PropertyMetadata(false, (d, e) => ((ZoomImageView)d).UpdateMeasurementCursor()));
    public static readonly DependencyProperty SelectedFreeContourIdProperty = DependencyProperty.Register(
        nameof(SelectedFreeContourId), typeof(Guid?), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty RectangleMeasurementsProperty = DependencyProperty.Register(
        nameof(RectangleMeasurements), typeof(ObservableCollection<RectangleMeasurement>), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).SetRectangleMeasurements(
            (ObservableCollection<RectangleMeasurement>?)e.OldValue, (ObservableCollection<RectangleMeasurement>?)e.NewValue)));
    public static readonly DependencyProperty IsRectangleMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsRectangleMeasurementMode), typeof(bool), typeof(ZoomImageView),
        new PropertyMetadata(false, (d, e) => ((ZoomImageView)d).UpdateMeasurementCursor()));
    public static readonly DependencyProperty SelectedRectangleIdProperty = DependencyProperty.Register(
        nameof(SelectedRectangleId), typeof(Guid?), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty PolylineMeasurementsProperty = DependencyProperty.Register(
        nameof(PolylineMeasurements), typeof(ObservableCollection<PolylineMeasurement>), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).SetPolylineMeasurements(
            (ObservableCollection<PolylineMeasurement>?)e.OldValue, (ObservableCollection<PolylineMeasurement>?)e.NewValue)));
    public static readonly DependencyProperty IsPolylineMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsPolylineMeasurementMode), typeof(bool), typeof(ZoomImageView),
        new PropertyMetadata(false, (d, e) => ((ZoomImageView)d).UpdateMeasurementCursor()));
    public static readonly DependencyProperty SelectedPolylineIdProperty = DependencyProperty.Register(
        nameof(SelectedPolylineId), typeof(Guid?), typeof(ZoomImageView),
        new PropertyMetadata(null, (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty ScaleBarVisibleProperty = DependencyProperty.Register(
        nameof(ScaleBarVisible), typeof(bool), typeof(ZoomImageView),
        new PropertyMetadata(false, (d, e) => ((ZoomImageView)d).OnScaleBarVisibilityChanged((bool)e.NewValue)));
    public static readonly DependencyProperty ScaleBarSelectedProperty = DependencyProperty.Register(
        nameof(ScaleBarSelected), typeof(bool), typeof(ZoomImageView),
        new PropertyMetadata(false, (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty ScaleBarPositionProperty = DependencyProperty.Register(
        nameof(ScaleBarPosition), typeof(Point?), typeof(ZoomImageView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty SignificantDigitsProperty = DependencyProperty.Register(
        nameof(SignificantDigits), typeof(int), typeof(ZoomImageView),
        new PropertyMetadata(2, (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty MeasurementLineColorProperty = DependencyProperty.Register(
        nameof(MeasurementLineColor), typeof(Color), typeof(ZoomImageView),
        new PropertyMetadata(Color.FromRgb(255, 255, 0), (d, e) => ((ZoomImageView)d).InvalidateVisual()));
    public static readonly DependencyProperty ScaleBarLengthMicrometersProperty = DependencyProperty.Register(
        nameof(ScaleBarLengthMicrometers), typeof(double), typeof(ZoomImageView),
        new PropertyMetadata(10d, (d, e) => ((ZoomImageView)d).InvalidateVisual()));

    private const double ZoomStep = 1.2;
    private const double MaxZoomFactor = 64;
    private readonly Grid _overlay = new() { Background = Brushes.Transparent };
    private readonly ScrollBar _horizontalScrollBar = new()
    {
        Orientation = Orientation.Horizontal,
        Height = 16,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(0, 0, 16, 0),
        Visibility = Visibility.Collapsed,
    };
    private readonly ScrollBar _verticalScrollBar = new()
    {
        Orientation = Orientation.Vertical,
        Width = 16,
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Stretch,
        Margin = new Thickness(0, 0, 0, 16),
        Visibility = Visibility.Collapsed,
    };
    private bool _updatingScrollBars;
    private WriteableBitmap? _liveBitmap;
    private double _imageWidth;
    private double _imageHeight;
    private double _fitScale = 1;
    private double _zoomFactor = 1;
    private double _scale = 1;
    private double _offsetX;
    private double _offsetY;
    private Size _lastViewportSize;
    private enum LineHandle { Start, End, Center }
    private enum CircleHandle { Top, Right, Bottom, Left, Center }
    private enum EllipseHandle { Axis1Positive, Axis1Negative, Axis2Positive, Axis2Negative, Center }
    private enum RectangleHandle { Axis1Positive, Axis1Negative, Axis2Positive, Axis2Negative, Center }

    private bool _isPanning;
    private bool _isDraggingScaleBar;
    private Point _scaleBarDragAnchor;
    private Point _scaleBarOriginalStart;
    private bool _isDrawingLine;
    private bool _isDraggingLineHandle;
    private bool _isDraggingCircleHandle;
    private bool _isDraggingEllipseHandle;
    private bool _isDraggingFreeContourNode;
    private bool _isDraggingPolylineNode;
    private bool _isDraggingRectangleHandle;
    private Guid? _draggedRectangleId;
    private RectangleHandle _draggedRectangleHandle;
    private Point _rectangleDragAnchor;
    private Point _rectangleOriginalCenter;
    private double _rectangleOriginalHalfWidth;
    private double _rectangleOriginalHalfHeight;
    private double _rectangleOriginalAngle;
    private Point? _pendingRectangleFirstPoint;
    private string? _rectangleConstructionError;
    private Guid? _draggedPolylineId;
    private int _draggedPolylineNodeIndex = -1;
    private readonly List<Point> _pendingPolylinePoints = [];
    private string? _polylineConstructionError;
    private Guid? _draggedFreeContourId;
    private int _draggedFreeContourNodeIndex = -1;
    private readonly List<Point> _pendingFreeContourPoints = [];
    private string? _freeContourConstructionError;
    private Guid? _draggedEllipseId;
    private EllipseHandle _draggedEllipseHandle;
    private Point _ellipseDragAnchor;
    private Point _ellipseOriginalCenter;
    private double _ellipseOriginalAxis1;
    private double _ellipseOriginalAxis2;
    private double _ellipseOriginalAngle;
    private readonly List<Point> _pendingEllipsePoints = [];
    private string? _ellipseConstructionError;
    private Guid? _draggedCircleId;
    private CircleHandle _draggedCircleHandle;
    private Point _circleDragAnchor;
    private Point _circleOriginalCenter;
    private double _circleOriginalRadius;
    private readonly List<Point> _pendingCirclePoints = [];
    private string? _circleConstructionError;
    private Guid? _draggedLineId;
    private LineHandle _draggedHandle;
    private Point _dragAnchorImage;
    private Point _dragOriginalStartImage;
    private Point _dragOriginalEndImage;
    private Point _lineStartImage;
    private Point _lineEndImage;
    private Point _lastPanPoint;

    public ZoomImageView()
    {
        ClipToBounds = true;
        Focusable = true;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        _overlay.Children.Add(_horizontalScrollBar);
        _overlay.Children.Add(_verticalScrollBar);
        Child = _overlay;
        _horizontalScrollBar.ValueChanged += OnHorizontalScrollBarValueChanged;
        _verticalScrollBar.ValueChanged += OnVerticalScrollBarValueChanged;
        PreviewMouseWheel += OnPreviewMouseWheel;
        AddHandler(Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler(OnPreviewMouseDown), handledEventsToo: true);
        AddHandler(Mouse.PreviewMouseMoveEvent, new MouseEventHandler(OnPreviewMouseMove), handledEventsToo: true);
        AddHandler(Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler(OnPreviewMouseUp), handledEventsToo: true);
        LostMouseCapture += OnLostMouseCapture;
    }

    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>Фактический масштаб в экранных пикселях на пиксель изображения (1 = 100%).</summary>
    public double ZoomFactor
    {
        get => (double)GetValue(ZoomFactorProperty);
        set => SetValue(ZoomFactorProperty, value);
    }

    /// <summary>Нормализованная область исходного изображения, видимая в элементе.</summary>
    public Rect ViewportRect
    {
        get => (Rect)GetValue(ViewportRectProperty);
        set => SetValue(ViewportRectProperty, value);
    }

    public ObservableCollection<LineMeasurement>? LineMeasurements
    {
        get => (ObservableCollection<LineMeasurement>?)GetValue(LineMeasurementsProperty);
        set => SetValue(LineMeasurementsProperty, value);
    }

    public bool IsLineMeasurementMode
    {
        get => (bool)GetValue(IsLineMeasurementModeProperty);
        set => SetValue(IsLineMeasurementModeProperty, value);
    }

    public double MicrometersPerPixel
    {
        get => (double)GetValue(MicrometersPerPixelProperty);
        set => SetValue(MicrometersPerPixelProperty, value);
    }

    public Guid? SelectedLineId
    {
        get => (Guid?)GetValue(SelectedLineIdProperty);
        set => SetValue(SelectedLineIdProperty, value);
    }

    public ObservableCollection<CircleMeasurement>? CircleMeasurements
    {
        get => (ObservableCollection<CircleMeasurement>?)GetValue(CircleMeasurementsProperty);
        set => SetValue(CircleMeasurementsProperty, value);
    }

    public bool IsCircleMeasurementMode
    {
        get => (bool)GetValue(IsCircleMeasurementModeProperty);
        set => SetValue(IsCircleMeasurementModeProperty, value);
    }

    public Guid? SelectedCircleId
    {
        get => (Guid?)GetValue(SelectedCircleIdProperty);
        set => SetValue(SelectedCircleIdProperty, value);
    }

    public ObservableCollection<EllipseMeasurement>? EllipseMeasurements
    {
        get => (ObservableCollection<EllipseMeasurement>?)GetValue(EllipseMeasurementsProperty);
        set => SetValue(EllipseMeasurementsProperty, value);
    }

    public bool IsEllipseMeasurementMode
    {
        get => (bool)GetValue(IsEllipseMeasurementModeProperty);
        set => SetValue(IsEllipseMeasurementModeProperty, value);
    }

    public Guid? SelectedEllipseId
    {
        get => (Guid?)GetValue(SelectedEllipseIdProperty);
        set => SetValue(SelectedEllipseIdProperty, value);
    }

    public ObservableCollection<FreeContourMeasurement>? FreeContourMeasurements
    {
        get => (ObservableCollection<FreeContourMeasurement>?)GetValue(FreeContourMeasurementsProperty);
        set => SetValue(FreeContourMeasurementsProperty, value);
    }

    public bool IsFreeContourMeasurementMode
    {
        get => (bool)GetValue(IsFreeContourMeasurementModeProperty);
        set => SetValue(IsFreeContourMeasurementModeProperty, value);
    }

    public Guid? SelectedFreeContourId
    {
        get => (Guid?)GetValue(SelectedFreeContourIdProperty);
        set => SetValue(SelectedFreeContourIdProperty, value);
    }

    public ObservableCollection<RectangleMeasurement>? RectangleMeasurements
    {
        get => (ObservableCollection<RectangleMeasurement>?)GetValue(RectangleMeasurementsProperty);
        set => SetValue(RectangleMeasurementsProperty, value);
    }

    public bool IsRectangleMeasurementMode
    {
        get => (bool)GetValue(IsRectangleMeasurementModeProperty);
        set => SetValue(IsRectangleMeasurementModeProperty, value);
    }

    public Guid? SelectedRectangleId
    {
        get => (Guid?)GetValue(SelectedRectangleIdProperty);
        set => SetValue(SelectedRectangleIdProperty, value);
    }

    public ObservableCollection<PolylineMeasurement>? PolylineMeasurements
    {
        get => (ObservableCollection<PolylineMeasurement>?)GetValue(PolylineMeasurementsProperty);
        set => SetValue(PolylineMeasurementsProperty, value);
    }

    public bool IsPolylineMeasurementMode
    {
        get => (bool)GetValue(IsPolylineMeasurementModeProperty);
        set => SetValue(IsPolylineMeasurementModeProperty, value);
    }

    public Guid? SelectedPolylineId
    {
        get => (Guid?)GetValue(SelectedPolylineIdProperty);
        set => SetValue(SelectedPolylineIdProperty, value);
    }

    public bool ScaleBarVisible
    {
        get => (bool)GetValue(ScaleBarVisibleProperty);
        set => SetValue(ScaleBarVisibleProperty, value);
    }

    public bool ScaleBarSelected
    {
        get => (bool)GetValue(ScaleBarSelectedProperty);
        set => SetValue(ScaleBarSelectedProperty, value);
    }

    public Point? ScaleBarPosition
    {
        get => (Point?)GetValue(ScaleBarPositionProperty);
        set => SetValue(ScaleBarPositionProperty, value);
    }

    public int SignificantDigits
    {
        get => (int)GetValue(SignificantDigitsProperty);
        set => SetValue(SignificantDigitsProperty, value);
    }

    public Color MeasurementLineColor
    {
        get => (Color)GetValue(MeasurementLineColorProperty);
        set => SetValue(MeasurementLineColorProperty, value);
    }

    public double ScaleBarLengthMicrometers
    {
        get => (double)GetValue(ScaleBarLengthMicrometersProperty);
        set => SetValue(ScaleBarLengthMicrometersProperty, value);
    }

    private void SetLineMeasurements(ObservableCollection<LineMeasurement>? oldValue, ObservableCollection<LineMeasurement>? newValue)
    {
        if (oldValue is not null) oldValue.CollectionChanged -= OnLineMeasurementsChanged;
        if (newValue is not null) newValue.CollectionChanged += OnLineMeasurementsChanged;
        InvalidateVisual();
    }

    private void OnLineMeasurementsChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private void SetCircleMeasurements(ObservableCollection<CircleMeasurement>? oldValue,
        ObservableCollection<CircleMeasurement>? newValue)
    {
        if (oldValue is not null) oldValue.CollectionChanged -= OnCircleMeasurementsChanged;
        if (newValue is not null) newValue.CollectionChanged += OnCircleMeasurementsChanged;
        InvalidateVisual();
    }

    private void OnCircleMeasurementsChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private void SetEllipseMeasurements(ObservableCollection<EllipseMeasurement>? oldValue,
        ObservableCollection<EllipseMeasurement>? newValue)
    {
        if (oldValue is not null) oldValue.CollectionChanged -= OnEllipseMeasurementsChanged;
        if (newValue is not null) newValue.CollectionChanged += OnEllipseMeasurementsChanged;
        InvalidateVisual();
    }

    private void OnEllipseMeasurementsChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private void SetFreeContourMeasurements(ObservableCollection<FreeContourMeasurement>? oldValue,
        ObservableCollection<FreeContourMeasurement>? newValue)
    {
        if (oldValue is not null) oldValue.CollectionChanged -= OnFreeContourMeasurementsChanged;
        if (newValue is not null) newValue.CollectionChanged += OnFreeContourMeasurementsChanged;
        InvalidateVisual();
    }

    private void OnFreeContourMeasurementsChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private void SetRectangleMeasurements(ObservableCollection<RectangleMeasurement>? oldValue,
        ObservableCollection<RectangleMeasurement>? newValue)
    {
        if (oldValue is not null) oldValue.CollectionChanged -= OnRectangleMeasurementsChanged;
        if (newValue is not null) newValue.CollectionChanged += OnRectangleMeasurementsChanged;
        InvalidateVisual();
    }

    private void OnRectangleMeasurementsChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private void SetPolylineMeasurements(ObservableCollection<PolylineMeasurement>? oldValue,
        ObservableCollection<PolylineMeasurement>? newValue)
    {
        if (oldValue is not null) oldValue.CollectionChanged -= OnPolylineMeasurementsChanged;
        if (newValue is not null) newValue.CollectionChanged += OnPolylineMeasurementsChanged;
        InvalidateVisual();
    }

    private void OnPolylineMeasurementsChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private void OnScaleBarVisibilityChanged(bool visible)
    {
        if (!visible) ScaleBarSelected = false;
        InvalidateVisual();
    }

    private void UpdateMeasurementCursor()
    {
        if (!IsLineMeasurementMode && _isDrawingLine)
        {
            _isDrawingLine = false;
            if (IsMouseCaptured) ReleaseMouseCapture();
        }
        if (!IsCircleMeasurementMode)
        {
            _pendingCirclePoints.Clear();
            _circleConstructionError = null;
        }
        if (!IsEllipseMeasurementMode)
        {
            _pendingEllipsePoints.Clear();
            _ellipseConstructionError = null;
        }
        if (!IsFreeContourMeasurementMode)
        {
            _pendingFreeContourPoints.Clear();
            _freeContourConstructionError = null;
        }
        if (!IsRectangleMeasurementMode)
        {
            _pendingRectangleFirstPoint = null;
            _rectangleConstructionError = null;
        }
        if (!IsPolylineMeasurementMode)
        {
            _pendingPolylinePoints.Clear();
            _polylineConstructionError = null;
        }
        if (!_isDrawingLine && !_isDraggingLineHandle && !_isDraggingCircleHandle && !_isDraggingEllipseHandle &&
            !_isDraggingFreeContourNode && !_isDraggingRectangleHandle && !_isDraggingPolylineNode && !_isDraggingScaleBar)
            Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode ||
                IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
        InvalidateVisual();
    }

    private void PublishZoomFactor()
    {
        double screenPixelScale = _scale * VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (!double.IsFinite(screenPixelScale) || Math.Abs(ZoomFactor - screenPixelScale) < 0.0001) return;
        SetCurrentValue(ZoomFactorProperty, screenPixelScale);
        BindingOperations.GetBindingExpression(this, ZoomFactorProperty)?.UpdateSource();
    }

    private void PublishViewportRect()
    {
        Rect viewport = new(0, 0, 1, 1);
        double scaledWidth = _imageWidth * _scale;
        double scaledHeight = _imageHeight * _scale;
        if (_imageWidth > 0 && _imageHeight > 0 && scaledWidth > 0 && scaledHeight > 0
            && RenderSize.Width > 0 && RenderSize.Height > 0)
        {
            double left = Math.Clamp(-_offsetX / scaledWidth, 0, 1);
            double top = Math.Clamp(-_offsetY / scaledHeight, 0, 1);
            double right = Math.Clamp((RenderSize.Width - _offsetX) / scaledWidth, 0, 1);
            double bottom = Math.Clamp((RenderSize.Height - _offsetY) / scaledHeight, 0, 1);
            viewport = new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        if (ViewportRect == viewport) return;
        SetCurrentValue(ViewportRectProperty, viewport);
        BindingOperations.GetBindingExpression(this, ViewportRectProperty)?.UpdateSource();
    }

    // Size the viewer from the available viewport, not from the image's natural resolution.
    protected override Size MeasureOverride(Size availableSize)
    {
        Size desired = base.MeasureOverride(availableSize);
        double width = double.IsInfinity(availableSize.Width) ? Math.Max(_imageWidth, desired.Width) : availableSize.Width;
        double height = double.IsInfinity(availableSize.Height) ? Math.Max(_imageHeight, desired.Height) : availableSize.Height;
        return new Size(Math.Max(0, width), Math.Max(0, height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Size arranged = base.ArrangeOverride(finalSize);
        bool viewportChanged = Math.Abs(finalSize.Width - _lastViewportSize.Width) > 0.5
            || Math.Abs(finalSize.Height - _lastViewportSize.Height) > 0.5;
        _lastViewportSize = finalSize;
        if (viewportChanged) FitToViewport(finalSize, resetZoom: false);
        else UpdateScrollBars(finalSize);
        return arranged;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (Source is null || _imageWidth <= 0 || _imageHeight <= 0 || _scale <= 0) return;

        drawingContext.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        drawingContext.DrawImage(Source,
            new Rect(_offsetX, _offsetY, _imageWidth * _scale, _imageHeight * _scale));
        if (LineMeasurements is not null)
        {
            foreach (var line in LineMeasurements)
            {
                Point start = new(line.StartX * _imageWidth, line.StartY * _imageHeight);
                Point end = new(line.EndX * _imageWidth, line.EndY * _imageHeight);
                bool selected = line.Id == SelectedLineId;
                DrawMeasurement(drawingContext, start, end, line.DistanceMicrometers, selected);
                if (selected) DrawLineHandles(drawingContext, start, end);
            }
        }
        if (CircleMeasurements is not null)
        {
            foreach (var circle in CircleMeasurements)
            {
                Point center = new(circle.CenterX * _imageWidth, circle.CenterY * _imageHeight);
                double radius = circle.RadiusFraction * _imageWidth;
                bool selected = circle.Id == SelectedCircleId;
                DrawCircleMeasurement(drawingContext, center, radius, circle.RadiusMicrometers, selected);
                if (selected) DrawCircleHandles(drawingContext, center, radius);
            }
        }
        if (EllipseMeasurements is not null)
        {
            foreach (var ellipse in EllipseMeasurements)
            {
                Point center = new(ellipse.CenterX * _imageWidth, ellipse.CenterY * _imageHeight);
                double axis1 = ellipse.SemiAxis1Fraction * _imageWidth;
                double axis2 = ellipse.SemiAxis2Fraction * _imageWidth;
                bool selected = ellipse.Id == SelectedEllipseId;
                DrawEllipseMeasurement(drawingContext, center, axis1, axis2, ellipse.AngleRadians,
                    ellipse.SemiAxis1Micrometers, ellipse.SemiAxis2Micrometers, selected);
                if (selected) DrawEllipseHandles(drawingContext, center, axis1, axis2, ellipse.AngleRadians);
            }
        }
        if (FreeContourMeasurements is not null)
        {
            foreach (var contour in FreeContourMeasurements)
            {
                bool selected = contour.Id == SelectedFreeContourId;
                DrawFreeContour(drawingContext, contour, selected);
                if (selected) DrawFreeContourNodes(drawingContext, contour.Vertices);
            }
        }
        DrawPendingFreeContour(drawingContext);
        if (!string.IsNullOrEmpty(_freeContourConstructionError))
            DrawMeasurementLabel(drawingContext, _freeContourConstructionError, new Point(10, 50));
        if (RectangleMeasurements is not null)
        {
            foreach (var rectangle in RectangleMeasurements)
            {
                bool selected = rectangle.Id == SelectedRectangleId;
                DrawRectangleMeasurement(drawingContext, rectangle, selected);
                if (selected) DrawRectangleHandles(drawingContext, rectangle);
            }
        }
        DrawPendingRectangle(drawingContext);
        if (!string.IsNullOrEmpty(_rectangleConstructionError))
            DrawMeasurementLabel(drawingContext, _rectangleConstructionError, new Point(10, 90));
        if (PolylineMeasurements is not null)
        {
            foreach (var polyline in PolylineMeasurements)
            {
                bool selected = polyline.Id == SelectedPolylineId;
                DrawPolyline(drawingContext, polyline, selected);
                if (selected) DrawPolylineNodes(drawingContext, polyline.Vertices);
            }
        }
        DrawPendingPolyline(drawingContext);
        if (!string.IsNullOrEmpty(_polylineConstructionError))
            DrawMeasurementLabel(drawingContext, _polylineConstructionError, new Point(10, 110));
        for (int i = 0; i < _pendingCirclePoints.Count; i++)
            DrawPendingCirclePoint(drawingContext, _pendingCirclePoints[i], i + 1);
        for (int i = 0; i < _pendingEllipsePoints.Count; i++)
            DrawPendingCirclePoint(drawingContext, _pendingEllipsePoints[i], i + 1);
        if (!string.IsNullOrEmpty(_circleConstructionError))
            DrawMeasurementLabel(drawingContext, _circleConstructionError, new Point(10, 10));
        if (!string.IsNullOrEmpty(_ellipseConstructionError))
            DrawMeasurementLabel(drawingContext, _ellipseConstructionError, new Point(10, 30));
        if (_isDrawingLine)
            DrawMeasurement(drawingContext, _lineStartImage, _lineEndImage,
                (_lineEndImage - _lineStartImage).Length * MicrometersPerPixel, selected: false);
        DrawScaleBar(drawingContext);
        drawingContext.Pop();
    }

    private void DrawMeasurement(DrawingContext context, Point startImage, Point endImage,
        double distanceMicrometers, bool selected)
    {
        Point start = ImageToView(startImage);
        Point end = ImageToView(endImage);
        var color = selected ? Color.FromRgb(64, 196, 255) : MeasurementLineColor;
        var linePen = new Pen(new SolidColorBrush(color), 2.2);
        context.DrawLine(linePen, start, end);

        string label = $"{FormatSignificantDigits(distanceMicrometers)} мкм";
        var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 13, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        Point middle = new((start.X + end.X) / 2, (start.Y + end.Y) / 2);
        double x = Math.Clamp(middle.X + 9, 2, Math.Max(2, RenderSize.Width - text.Width - 14));
        double y = middle.Y - text.Height - 8;
        if (y < 2) y = Math.Min(RenderSize.Height - text.Height - 8, middle.Y + 10);
        y = Math.Clamp(y, 2, Math.Max(2, RenderSize.Height - text.Height - 8));
        var labelRect = new Rect(x, y, text.Width + 12, text.Height + 6);
        context.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220, 24, 28, 32)), null,
            labelRect, 4, 4);
        context.DrawText(text, new Point(x + 6, y + 3));
    }

    private void DrawLineHandles(DrawingContext context, Point startImage, Point endImage)
    {
        Point start = ImageToView(startImage);
        Point end = ImageToView(endImage);
        Point center = new((start.X + end.X) / 2, (start.Y + end.Y) / 2);
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        context.DrawEllipse(Brushes.White, outline, start, 6.5, 6.5);
        context.DrawEllipse(Brushes.White, outline, end, 6.5, 6.5);
        context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 145, 0)), outline, center, 5.5, 5.5);
    }

    private void DrawCircleMeasurement(DrawingContext context, Point centerImage, double radiusPixels,
        double radiusMicrometers, bool selected)
    {
        Point center = ImageToView(centerImage);
        double screenRadius = radiusPixels * _scale;
        var color = selected ? Color.FromRgb(64, 196, 255) : MeasurementLineColor;
        context.DrawEllipse(null, new Pen(new SolidColorBrush(color), 2.2), center, screenRadius, screenRadius);
        string label = $"R = {FormatSignificantDigits(radiusMicrometers)} мкм";
        DrawMeasurementLabel(context, label, new Point(center.X + screenRadius + 8, center.Y - 10));
    }

    private void DrawCircleHandles(DrawingContext context, Point centerImage, double radiusPixels)
    {
        Point center = ImageToView(centerImage);
        double radius = radiusPixels * _scale;
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        var fill = Brushes.White;
        context.DrawEllipse(fill, outline, new Point(center.X, center.Y - radius), 6.5, 6.5);
        context.DrawEllipse(fill, outline, new Point(center.X + radius, center.Y), 6.5, 6.5);
        context.DrawEllipse(fill, outline, new Point(center.X, center.Y + radius), 6.5, 6.5);
        context.DrawEllipse(fill, outline, new Point(center.X - radius, center.Y), 6.5, 6.5);
        context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 145, 0)), outline, center, 5.5, 5.5);
    }

    private void DrawEllipseMeasurement(DrawingContext context, Point centerImage, double axis1Pixels,
        double axis2Pixels, double angleRadians, double axis1Micrometers, double axis2Micrometers, bool selected)
    {
        Point center = ImageToView(centerImage);
        double cosine = Math.Cos(angleRadians);
        double sine = Math.Sin(angleRadians);
        var transform = new MatrixTransform(new Matrix(
            cosine * _scale, sine * _scale, -sine * _scale, cosine * _scale, center.X, center.Y));
        context.PushTransform(transform);
        var color = selected ? Color.FromRgb(64, 196, 255) : MeasurementLineColor;
        context.DrawEllipse(null, new Pen(new SolidColorBrush(color), 2.2), new Point(0, 0),
            axis1Pixels, axis2Pixels);
        context.Pop();

        string label = $"a = {FormatSignificantDigits(axis1Micrometers)} мкм; b = {FormatSignificantDigits(axis2Micrometers)} мкм";
        Point labelAnchor = new(center.X + Math.Cos(angleRadians) * axis1Pixels * _scale + 8,
            center.Y + Math.Sin(angleRadians) * axis1Pixels * _scale - 10);
        DrawMeasurementLabel(context, label, labelAnchor);
    }

    private void DrawEllipseHandles(DrawingContext context, Point centerImage, double axis1Pixels,
        double axis2Pixels, double angleRadians)
    {
        Point center = ImageToView(centerImage);
        double cosine = Math.Cos(angleRadians);
        double sine = Math.Sin(angleRadians);
        double a = axis1Pixels * _scale;
        double b = axis2Pixels * _scale;
        Point axis1Positive = new(center.X + cosine * a, center.Y + sine * a);
        Point axis1Negative = new(center.X - cosine * a, center.Y - sine * a);
        Point axis2Positive = new(center.X - sine * b, center.Y + cosine * b);
        Point axis2Negative = new(center.X + sine * b, center.Y - cosine * b);
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        foreach (var point in new[] { axis1Positive, axis1Negative, axis2Positive, axis2Negative })
            context.DrawEllipse(Brushes.White, outline, point, 6.5, 6.5);
        context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 145, 0)), outline, center, 5.5, 5.5);
    }

    private void DrawFreeContour(DrawingContext context, FreeContourMeasurement contour, bool selected)
    {
        if (contour.Vertices.Length < 3) return;
        Point[] screenPoints = contour.Vertices
            .Select(point => ImageToView(new Point(point.X * _imageWidth, point.Y * _imageHeight)))
            .ToArray();
        var geometry = new StreamGeometry();
        using (var geometryContext = geometry.Open())
        {
            geometryContext.BeginFigure(screenPoints[0], isFilled: true, isClosed: true);
            geometryContext.PolyLineTo(screenPoints.Skip(1).ToArray(), isStroked: true, isSmoothJoin: false);
        }
        geometry.Freeze();
        Color color = selected ? Color.FromRgb(64, 196, 255) : MeasurementLineColor;
        var pen = new Pen(new SolidColorBrush(color), 2.2);
        var fill = new SolidColorBrush(Color.FromArgb(24, color.R, color.G, color.B));
        context.DrawGeometry(fill, pen, geometry);

        Point labelAnchor = new(screenPoints.Average(point => point.X) + 8,
            screenPoints.Average(point => point.Y) - 10);
        DrawMeasurementLabel(context,
            $"S = {FormatSignificantDigits(contour.AreaMicrometersSquared)} мкм²", labelAnchor);
    }

    private void DrawFreeContourNodes(DrawingContext context, IReadOnlyList<Point> normalizedVertices)
    {
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        for (int i = 0; i < normalizedVertices.Count; i++)
        {
            Point point = ImageToView(new Point(normalizedVertices[i].X * _imageWidth,
                normalizedVertices[i].Y * _imageHeight));
            context.DrawEllipse(Brushes.White, outline, point, 6.5, 6.5);
            var number = new FormattedText((i + 1).ToString(CultureInfo.CurrentCulture),
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10,
                Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            context.DrawText(number, new Point(point.X + 8, point.Y + 3));
        }
    }

    private void DrawPendingFreeContour(DrawingContext context)
    {
        if (_pendingFreeContourPoints.Count == 0) return;
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(64, 196, 255)), 2.2);
        for (int i = 1; i < _pendingFreeContourPoints.Count; i++)
            context.DrawLine(pen, ImageToView(_pendingFreeContourPoints[i - 1]),
                ImageToView(_pendingFreeContourPoints[i]));
        for (int i = 0; i < _pendingFreeContourPoints.Count; i++)
            DrawPendingCirclePoint(context, _pendingFreeContourPoints[i], i + 1);
        DrawMeasurementLabel(context, "ЛКМ — добавить узел; ПКМ — замкнуть контур", new Point(10, 70));
    }

    private void DrawRectangleMeasurement(DrawingContext context, RectangleMeasurement rectangle, bool selected)
    {
        Point center = ImageToView(new Point(rectangle.CenterX * _imageWidth, rectangle.CenterY * _imageHeight));
        double halfWidth = rectangle.HalfWidthFraction * _imageWidth;
        double halfHeight = rectangle.HalfHeightFraction * _imageWidth;
        var transform = new MatrixTransform(new Matrix(
            Math.Cos(rectangle.AngleRadians) * _scale, Math.Sin(rectangle.AngleRadians) * _scale,
            -Math.Sin(rectangle.AngleRadians) * _scale, Math.Cos(rectangle.AngleRadians) * _scale,
            center.X, center.Y));
        context.PushTransform(transform);
        Color color = selected ? Color.FromRgb(64, 196, 255) : MeasurementLineColor;
        context.DrawRectangle(new SolidColorBrush(Color.FromArgb(22, color.R, color.G, color.B)),
            new Pen(new SolidColorBrush(color), 2.2), new Rect(-halfWidth, -halfHeight, halfWidth * 2, halfHeight * 2));
        context.Pop();
        string label = $"{FormatSignificantDigits(rectangle.WidthMicrometers)} × {FormatSignificantDigits(rectangle.HeightMicrometers)} мкм";
        Point labelAnchor = new(center.X + Math.Cos(rectangle.AngleRadians) * halfWidth * _scale + 8,
            center.Y + Math.Sin(rectangle.AngleRadians) * halfWidth * _scale - 10);
        DrawMeasurementLabel(context, label, labelAnchor);
    }

    private void DrawRectangleHandles(DrawingContext context, RectangleMeasurement rectangle)
    {
        Point center = ImageToView(new Point(rectangle.CenterX * _imageWidth, rectangle.CenterY * _imageHeight));
        double halfWidth = rectangle.HalfWidthFraction * _imageWidth * _scale;
        double halfHeight = rectangle.HalfHeightFraction * _imageWidth * _scale;
        double cosine = Math.Cos(rectangle.AngleRadians);
        double sine = Math.Sin(rectangle.AngleRadians);
        Point axis1Positive = new(center.X + cosine * halfWidth, center.Y + sine * halfWidth);
        Point axis1Negative = new(center.X - cosine * halfWidth, center.Y - sine * halfWidth);
        Point axis2Positive = new(center.X - sine * halfHeight, center.Y + cosine * halfHeight);
        Point axis2Negative = new(center.X + sine * halfHeight, center.Y - cosine * halfHeight);
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        foreach (var point in new[] { axis1Positive, axis1Negative, axis2Positive, axis2Negative })
            context.DrawEllipse(Brushes.White, outline, point, 6.5, 6.5);
        context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 145, 0)), outline, center, 5.5, 5.5);
    }

    private void DrawPendingRectangle(DrawingContext context)
    {
        if (_pendingRectangleFirstPoint is not { } point) return;
        DrawPendingCirclePoint(context, point, 1);
        DrawMeasurementLabel(context, "ЛКМ — вторая диагональная точка", new Point(10, 90));
    }

    private void DrawPolyline(DrawingContext context, PolylineMeasurement polyline, bool selected)
    {
        if (polyline.Vertices.Length < 2) return;
        Point[] points = polyline.Vertices.Select(point =>
            ImageToView(new Point(point.X * _imageWidth, point.Y * _imageHeight))).ToArray();
        Color color = selected ? Color.FromRgb(64, 196, 255) : MeasurementLineColor;
        var pen = new Pen(new SolidColorBrush(color), 2.2);
        for (int i = 1; i < points.Length; i++) context.DrawLine(pen, points[i - 1], points[i]);
        Point labelAnchor = new(points.Average(point => point.X) + 8, points.Average(point => point.Y) - 10);
        DrawMeasurementLabel(context, $"L = {FormatSignificantDigits(polyline.LengthMicrometers)} мкм", labelAnchor);
    }

    private void DrawPolylineNodes(DrawingContext context, IReadOnlyList<Point> normalizedVertices)
    {
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        for (int i = 0; i < normalizedVertices.Count; i++)
        {
            Point point = ImageToView(new Point(normalizedVertices[i].X * _imageWidth,
                normalizedVertices[i].Y * _imageHeight));
            context.DrawEllipse(Brushes.White, outline, point, 6.5, 6.5);
            var number = new FormattedText((i + 1).ToString(CultureInfo.CurrentCulture),
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10,
                Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            context.DrawText(number, new Point(point.X + 8, point.Y + 3));
        }
    }

    private void DrawPendingPolyline(DrawingContext context)
    {
        if (_pendingPolylinePoints.Count == 0) return;
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(64, 196, 255)), 2.2);
        for (int i = 1; i < _pendingPolylinePoints.Count; i++)
            context.DrawLine(pen, ImageToView(_pendingPolylinePoints[i - 1]), ImageToView(_pendingPolylinePoints[i]));
        for (int i = 0; i < _pendingPolylinePoints.Count; i++)
            DrawPendingCirclePoint(context, _pendingPolylinePoints[i], i + 1);
        DrawMeasurementLabel(context, "ЛКМ — добавить узел; ПКМ — завершить ломаную", new Point(10, 130));
    }

    private void DrawScaleBar(DrawingContext context)
    {
        if (!TryGetScaleBarLayout(out Point start, out double lengthPixels, out double lengthMicrometers)) return;
        Point end = new(start.X + lengthPixels, start.Y);
        var shadow = new Pen(new SolidColorBrush(Color.FromArgb(220, 20, 24, 28)), 5);
        var line = new Pen(Brushes.White, 2.6);
        context.DrawLine(shadow, start, end);
        context.DrawLine(line, start, end);
        context.DrawLine(shadow, new Point(start.X, start.Y - 6), new Point(start.X, start.Y + 6));
        context.DrawLine(shadow, new Point(end.X, end.Y - 6), new Point(end.X, end.Y + 6));
        context.DrawLine(line, new Point(start.X, start.Y - 6), new Point(start.X, start.Y + 6));
        context.DrawLine(line, new Point(end.X, end.Y - 6), new Point(end.X, end.Y + 6));
        string label = $"{FormatSignificantDigits(lengthMicrometers)} мкм";
        var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 13, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        DrawMeasurementLabel(context, label, new Point(start.X + (lengthPixels - text.Width) / 2,
            start.Y - text.Height - 10));
        if (ScaleBarSelected)
        {
            var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
            var handle = new SolidColorBrush(Color.FromRgb(255, 145, 0));
            context.DrawEllipse(handle, outline, start, 5, 5);
            context.DrawEllipse(handle, outline, end, 5, 5);
        }
    }

    private bool TryGetScaleBarLayout(out Point start, out double lengthPixels, out double lengthMicrometers)
    {
        start = default;
        lengthPixels = lengthMicrometers = 0;
        if (!ScaleBarVisible || !double.IsFinite(MicrometersPerPixel) || MicrometersPerPixel <= 0 ||
            !double.IsFinite(ScaleBarLengthMicrometers) || ScaleBarLengthMicrometers <= 0 ||
            !double.IsFinite(_scale) || _scale <= 0 || RenderSize.Width <= 16 || RenderSize.Height <= 16)
            return false;

        lengthMicrometers = ScaleBarLengthMicrometers;
        lengthPixels = lengthMicrometers / MicrometersPerPixel * _scale;
        double maxLength = Math.Max(1, RenderSize.Width - 48);
        if (lengthPixels > maxLength)
        {
            double maxMicrometers = maxLength * MicrometersPerPixel / _scale;
            if (!double.IsFinite(maxMicrometers) || maxMicrometers <= 0) return false;
            double unit = Math.Pow(10, Math.Floor(Math.Log10(maxMicrometers)));
            double scaled = maxMicrometers / unit;
            double nice = scaled >= 5 ? 5 : scaled >= 2 ? 2 : 1;
            lengthMicrometers = nice * unit;
            lengthPixels = lengthMicrometers / MicrometersPerPixel * _scale;
        }
        if (!double.IsFinite(lengthPixels) || lengthPixels <= 0) return false;

        if (ScaleBarPosition is { } position && double.IsFinite(position.X) && double.IsFinite(position.Y))
            start = new Point(position.X * RenderSize.Width, position.Y * RenderSize.Height);
        else
            start = new Point(RenderSize.Width - lengthPixels - 24, RenderSize.Height - 26);
        double maxX = Math.Max(8, RenderSize.Width - lengthPixels - 8);
        double maxY = Math.Max(18, RenderSize.Height - 12);
        start = new Point(Math.Clamp(start.X, 8, maxX), Math.Clamp(start.Y, 18, maxY));
        return true;
    }

    private double GetScaleBarLengthOnScreen()
    {
        return TryGetScaleBarLayout(out _, out double lengthPixels, out _) ? lengthPixels : 0;
    }

    private bool IsScaleBarHit(Point viewPoint)
    {
        if (!TryGetScaleBarLayout(out Point start, out double lengthPixels, out _)) return false;
        return new Rect(start.X - 14, start.Y - 28, lengthPixels + 28, 42).Contains(viewPoint);
    }

    private void BeginScaleBarDrag(Point viewPoint)
    {
        if (!TryGetScaleBarLayout(out Point start, out _, out _) || !Mouse.Capture(this, CaptureMode.Element)) return;
        ClearSelection();
        _isDraggingScaleBar = true;
        ScaleBarSelected = true;
        _scaleBarDragAnchor = viewPoint;
        _scaleBarOriginalStart = start;
        Cursor = Cursors.SizeAll;
    }

    private void UpdateScaleBarDrag(Point viewPoint)
    {
        if (!_isDraggingScaleBar || RenderSize.Width <= 0 || RenderSize.Height <= 0) return;
        double length = GetScaleBarLengthOnScreen();
        if (length <= 0) return;
        Vector delta = viewPoint - _scaleBarDragAnchor;
        Point desired = _scaleBarOriginalStart + delta;
        double x = Math.Clamp(desired.X, 8, Math.Max(8, RenderSize.Width - length - 8));
        double y = Math.Clamp(desired.Y, 18, Math.Max(18, RenderSize.Height - 12));
        var normalized = new Point(x / RenderSize.Width, y / RenderSize.Height);
        if (ScaleBarPosition == normalized) return;
        SetCurrentValue(ScaleBarPositionProperty, (Point?)normalized);
        BindingOperations.GetBindingExpression(this, ScaleBarPositionProperty)?.UpdateSource();
        InvalidateVisual();
    }

    private void EndScaleBarDrag()
    {
        _isDraggingScaleBar = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode ||
            IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
    }

    private void DrawPendingCirclePoint(DrawingContext context, Point imagePoint, int number)
    {
        Point point = ImageToView(imagePoint);
        var outline = new Pen(new SolidColorBrush(Color.FromRgb(25, 30, 35)), 1.5);
        context.DrawEllipse(new SolidColorBrush(Color.FromRgb(64, 196, 255)), outline, point, 6, 6);
        var text = new FormattedText(number.ToString(CultureInfo.CurrentCulture), CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, Brushes.Black,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        context.DrawText(text, new Point(point.X + 8, point.Y - 8));
    }

    private void DrawMeasurementLabel(DrawingContext context, string label, Point location)
    {
        var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 13, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        double x = Math.Clamp(location.X, 2, Math.Max(2, RenderSize.Width - text.Width - 14));
        double y = Math.Clamp(location.Y, 2, Math.Max(2, RenderSize.Height - text.Height - 8));
        var labelRect = new Rect(x, y, text.Width + 12, text.Height + 6);
        context.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220, 24, 28, 32)), null,
            labelRect, 4, 4);
        context.DrawText(text, new Point(x + 6, y + 3));
    }

    private Point ImageToView(Point imagePoint) =>
        new(_offsetX + imagePoint.X * _scale, _offsetY + imagePoint.Y * _scale);

    private string FormatSignificantDigits(double value)
    {
        if (!double.IsFinite(value) || value <= 0) return "0";
        int digits = Math.Clamp(SignificantDigits, 2, 4);
        int exponent = (int)Math.Floor(Math.Log10(value));
        int decimalPlaces = digits - 1 - exponent;
        if (decimalPlaces < 0)
        {
            double unit = Math.Pow(10, -decimalPlaces);
            double roundedInteger = Math.Round(value / unit, MidpointRounding.AwayFromZero) * unit;
            return roundedInteger.ToString("0", CultureInfo.CurrentCulture);
        }

        decimalPlaces = Math.Clamp(decimalPlaces, 0, 15);
        double rounded = Math.Round(value, decimalPlaces, MidpointRounding.AwayFromZero);
        if (rounded >= Math.Pow(10, exponent + 1))
        {
            exponent++;
            decimalPlaces = digits - 1 - exponent;
            if (decimalPlaces < 0)
            {
                double unit = Math.Pow(10, -decimalPlaces);
                double roundedInteger = Math.Round(value / unit, MidpointRounding.AwayFromZero) * unit;
                return roundedInteger.ToString("0", CultureInfo.CurrentCulture);
            }
            decimalPlaces = Math.Clamp(decimalPlaces, 0, 15);
            rounded = Math.Round(value, decimalPlaces, MidpointRounding.AwayFromZero);
        }
        string format = decimalPlaces == 0 ? "0" : "0." + new string('0', decimalPlaces);
        return rounded.ToString(format, CultureInfo.CurrentCulture);
    }

    private void SetSource(ImageSource? source)
    {
        if (_isPanning) EndPanning();
        if (_isDrawingLine || _isDraggingLineHandle || _isDraggingCircleHandle || _isDraggingEllipseHandle ||
            _isDraggingFreeContourNode || _isDraggingRectangleHandle || _isDraggingPolylineNode || _isDraggingScaleBar)
        {
            _isDrawingLine = false;
            _isDraggingLineHandle = false;
            _isDraggingCircleHandle = false;
            _isDraggingEllipseHandle = false;
            _isDraggingFreeContourNode = false;
            _isDraggingRectangleHandle = false;
            _isDraggingPolylineNode = false;
            _isDraggingScaleBar = false;
            _draggedLineId = null;
            _draggedCircleId = null;
            _draggedEllipseId = null;
            _draggedFreeContourId = null;
            _draggedFreeContourNodeIndex = -1;
            _draggedRectangleId = null;
            _draggedPolylineId = null;
            _draggedPolylineNodeIndex = -1;
            if (IsMouseCaptured) ReleaseMouseCapture();
        }
        _pendingCirclePoints.Clear();
        _circleConstructionError = null;
        _pendingEllipsePoints.Clear();
        _ellipseConstructionError = null;
        _pendingFreeContourPoints.Clear();
        _freeContourConstructionError = null;
        _pendingRectangleFirstPoint = null;
        _rectangleConstructionError = null;
        _pendingPolylinePoints.Clear();
        _polylineConstructionError = null;
        bool preserveZoom = source is BitmapSource bitmapSource
            && bitmapSource.PixelWidth == _imageWidth
            && bitmapSource.PixelHeight == _imageHeight
            && _imageWidth > 0 && _imageHeight > 0;
        if (_liveBitmap is not null) _liveBitmap.Changed -= OnLiveBitmapChanged;
        _liveBitmap = source as WriteableBitmap;
        if (_liveBitmap is not null) _liveBitmap.Changed += OnLiveBitmapChanged;

        if (source is BitmapSource bitmap)
        {
            _imageWidth = bitmap.PixelWidth;
            _imageHeight = bitmap.PixelHeight;
        }
        else if (source is not null && source.Width > 0 && source.Height > 0)
        {
            _imageWidth = source.Width;
            _imageHeight = source.Height;
        }
        else
        {
            _imageWidth = _imageHeight = 0;
        }

        if (!preserveZoom) _zoomFactor = 1;
        InvalidateMeasure();
        FitToViewport(RenderSize, resetZoom: !preserveZoom);
        UpdateScrollBars(RenderSize);
        InvalidateVisual();
    }

    private void FitToViewport(Size viewport, bool resetZoom)
    {
        if (_imageWidth <= 0 || _imageHeight <= 0 || viewport.Width <= 0 || viewport.Height <= 0) return;
        double oldZoom = _zoomFactor;
        _fitScale = Math.Min(viewport.Width / _imageWidth, viewport.Height / _imageHeight);
        if (!double.IsFinite(_fitScale) || _fitScale <= 0) return;

        _zoomFactor = resetZoom ? 1 : Math.Clamp(oldZoom, 1, MaxZoomFactor);
        _scale = _fitScale * _zoomFactor;
        CenterImage(viewport);
        UpdateScrollBars(viewport);
        PublishZoomFactor();
    }

    private void CenterImage(Size viewport)
    {
        _offsetX = (viewport.Width - _imageWidth * _scale) / 2;
        _offsetY = (viewport.Height - _imageHeight * _scale) / 2;
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_imageWidth <= 0 || _imageHeight <= 0 || _fitScale <= 0) return;

        Point cursor = e.GetPosition(this);
        double imageX = (cursor.X - _offsetX) / _scale;
        double imageY = (cursor.Y - _offsetY) / _scale;
        double multiplier = e.Delta > 0 ? ZoomStep : 1 / ZoomStep;
        double nextZoom = Math.Clamp(_zoomFactor * multiplier, 1, MaxZoomFactor);
        if (Math.Abs(nextZoom - _zoomFactor) < 0.0001) return;

        _zoomFactor = nextZoom;
        _scale = _fitScale * _zoomFactor;
        if (_zoomFactor == 1)
        {
            CenterImage(RenderSize);
        }
        else
        {
            // Keep the same image pixel under the cursor after changing scale.
            _offsetX = cursor.X - imageX * _scale;
            _offsetY = cursor.Y - imageY * _scale;
        }

        PublishZoomFactor();
        UpdateScrollBars(RenderSize);
        InvalidateVisual();
        e.Handled = true;
    }

    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Right && IsFreeContourMeasurementMode)
        {
            if (_pendingFreeContourPoints.Count > 0) CompleteFreeContour();
            e.Handled = true;
            return;
        }
        if (e.ChangedButton == MouseButton.Right && IsPolylineMeasurementMode)
        {
            if (_pendingPolylinePoints.Count > 0) CompletePolyline();
            e.Handled = true;
            return;
        }
        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
        if (_horizontalScrollBar.IsMouseOver || _verticalScrollBar.IsMouseOver)
        {
            ClearSelection();
            return;
        }
        if (_imageWidth <= 0 || _imageHeight <= 0 || _scale <= 0) return;

        Point viewPoint = e.GetPosition(this);
        if (IsScaleBarHit(viewPoint))
        {
            BeginScaleBarDrag(viewPoint);
            e.Handled = true;
            return;
        }
        var imageBounds = new Rect(_offsetX, _offsetY, _imageWidth * _scale, _imageHeight * _scale);
        if (!imageBounds.Contains(viewPoint))
        {
            ClearSelection();
            return;
        }

        if (SelectedCircleId is not null && FindSelectedCircleHandleAt(viewPoint) is { } circleHandle &&
            double.IsFinite(MicrometersPerPixel) && MicrometersPerPixel > 0)
        {
            BeginSelectedCircleHandleDrag(circleHandle, viewPoint);
            e.Handled = true;
            return;
        }
        if (SelectedLineId is not null && FindSelectedHandleAt(viewPoint) is { } lineHandle &&
            double.IsFinite(MicrometersPerPixel) && MicrometersPerPixel > 0)
        {
            BeginSelectedHandleDrag(lineHandle, viewPoint);
            e.Handled = true;
            return;
        }
        if (SelectedEllipseId is not null && FindSelectedEllipseHandleAt(viewPoint) is { } ellipseHandle &&
            double.IsFinite(MicrometersPerPixel) && MicrometersPerPixel > 0)
        {
            BeginSelectedEllipseHandleDrag(ellipseHandle, viewPoint);
            e.Handled = true;
            return;
        }
        if (SelectedRectangleId is not null && FindSelectedRectangleHandleAt(viewPoint) is { } rectangleHandle &&
            double.IsFinite(MicrometersPerPixel) && MicrometersPerPixel > 0)
        {
            BeginRectangleHandleDrag(rectangleHandle, viewPoint);
            e.Handled = true;
            return;
        }
        if (SelectedPolylineId is not null && FindSelectedPolylineNodeAt(viewPoint) is { } polylineNode &&
            double.IsFinite(MicrometersPerPixel) && MicrometersPerPixel > 0)
        {
            BeginPolylineNodeDrag(polylineNode);
            e.Handled = true;
            return;
        }
        if (SelectedFreeContourId is not null && FindSelectedFreeContourNodeAt(viewPoint) is { } contourNode &&
            double.IsFinite(MicrometersPerPixel) && MicrometersPerPixel > 0)
        {
            BeginFreeContourNodeDrag(contourNode);
            e.Handled = true;
            return;
        }

        if (FindPolylineAt(viewPoint) is { } polyline)
        {
            ClearSelection();
            SelectedPolylineId = polyline.Id;
            Focus();
            Cursor = Cursors.Hand;
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (FindRectangleAt(viewPoint) is { } rectangle)
        {
            ClearSelection();
            SelectedRectangleId = rectangle.Id;
            Focus();
            Cursor = Cursors.Hand;
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (FindFreeContourAt(viewPoint) is { } freeContour)
        {
            ClearSelection();
            SelectedFreeContourId = freeContour.Id;
            Focus();
            Cursor = Cursors.Hand;
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (FindEllipseAt(viewPoint) is { } ellipse)
        {
            ClearSelection();
            SelectedEllipseId = ellipse.Id;
            Focus();
            Cursor = Cursors.Hand;
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (FindCircleAt(viewPoint) is { } circle)
        {
            ClearSelection();
            SelectedCircleId = circle.Id;
            Focus();
            Cursor = Cursors.Hand;
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (FindLineAt(viewPoint) is { } line)
        {
            ClearSelection();
            SelectedLineId = line.Id;
            Focus();
            Cursor = Cursors.Hand;
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (SelectedLineId is not null || SelectedCircleId is not null || SelectedEllipseId is not null ||
            SelectedFreeContourId is not null || SelectedRectangleId is not null || SelectedPolylineId is not null || ScaleBarSelected)
        {
            ClearSelection();
            e.Handled = true;
            return;
        }

        if (IsCircleMeasurementMode)
        {
            if (!double.IsFinite(MicrometersPerPixel) || MicrometersPerPixel <= 0) return;
            AddCircleConstructionPoint(ViewToImage(viewPoint));
            e.Handled = true;
            return;
        }
        if (IsEllipseMeasurementMode)
        {
            if (!double.IsFinite(MicrometersPerPixel) || MicrometersPerPixel <= 0) return;
            AddEllipseConstructionPoint(ViewToImage(viewPoint));
            e.Handled = true;
            return;
        }
        if (IsFreeContourMeasurementMode)
        {
            if (!double.IsFinite(MicrometersPerPixel) || MicrometersPerPixel <= 0) return;
            AddFreeContourPoint(ViewToImage(viewPoint));
            e.Handled = true;
            return;
        }
        if (IsRectangleMeasurementMode)
        {
            if (!double.IsFinite(MicrometersPerPixel) || MicrometersPerPixel <= 0) return;
            AddRectangleConstructionPoint(ViewToImage(viewPoint));
            e.Handled = true;
            return;
        }
        if (IsPolylineMeasurementMode)
        {
            if (!double.IsFinite(MicrometersPerPixel) || MicrometersPerPixel <= 0) return;
            AddPolylinePoint(ViewToImage(viewPoint));
            e.Handled = true;
            return;
        }
        if (IsLineMeasurementMode)
        {
            if (!double.IsFinite(MicrometersPerPixel) || MicrometersPerPixel <= 0) return;
            if (!Mouse.Capture(this, CaptureMode.Element)) return;
            _lineStartImage = _lineEndImage = ViewToImage(viewPoint);
            _isDrawingLine = true;
            Cursor = Cursors.Cross;
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (!CanPan(RenderSize) || !Mouse.Capture(this, CaptureMode.Element)) return;
        _isPanning = true;
        _lastPanPoint = viewPoint;
        Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    private void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_isDraggingScaleBar)
        {
            UpdateScaleBarDrag(e.GetPosition(this));
            if (Mouse.LeftButton != MouseButtonState.Pressed) EndScaleBarDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingRectangleHandle)
        {
            UpdateRectangleHandle(e.GetPosition(this));
            if (Mouse.LeftButton != MouseButtonState.Pressed) EndRectangleHandleDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingPolylineNode)
        {
            UpdateDraggedPolylineNode(e.GetPosition(this));
            if (Mouse.LeftButton != MouseButtonState.Pressed) EndPolylineNodeDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingFreeContourNode)
        {
            UpdateDraggedFreeContourNode(e.GetPosition(this));
            if (Mouse.LeftButton != MouseButtonState.Pressed)
                EndFreeContourNodeDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingEllipseHandle)
        {
            UpdateSelectedEllipseHandle(e.GetPosition(this));
            if (Mouse.LeftButton != MouseButtonState.Pressed)
                EndSelectedEllipseHandleDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingCircleHandle)
        {
            UpdateSelectedCircleHandle(e.GetPosition(this));
            if (Mouse.LeftButton != MouseButtonState.Pressed)
                EndSelectedCircleHandleDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingLineHandle)
        {
            UpdateSelectedLineHandle(e.GetPosition(this));
            if (Mouse.LeftButton != MouseButtonState.Pressed)
                EndSelectedLineHandleDrag();
            e.Handled = true;
            return;
        }
        if (_isDrawingLine)
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed)
            {
                CompleteLine();
                return;
            }
            _lineEndImage = ViewToImage(e.GetPosition(this));
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (!_isPanning)
        {
            Point pointer = e.GetPosition(this);
            Cursor = IsScaleBarHit(pointer) || FindSelectedPolylineNodeAt(pointer) is not null || FindSelectedRectangleHandleAt(pointer) is not null ||
                FindSelectedFreeContourNodeAt(pointer) is not null || FindSelectedEllipseHandleAt(pointer) is not null ||
                FindSelectedCircleHandleAt(pointer) is not null || FindSelectedHandleAt(pointer) is not null
                ? Cursors.SizeAll
                : FindPolylineAt(pointer) is not null || FindRectangleAt(pointer) is not null ||
                    FindFreeContourAt(pointer) is not null || FindEllipseAt(pointer) is not null ||
                    FindCircleAt(pointer) is not null || FindLineAt(pointer) is not null
                    ? Cursors.Hand
                    : IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode ||
                        IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
            if (IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode ||
                IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode) return;
        }
        if (!_isPanning) return;
        if (Mouse.LeftButton != MouseButtonState.Pressed)
        {
            EndPanning();
            return;
        }

        Point current = e.GetPosition(this);
        _offsetX += current.X - _lastPanPoint.X;
        _offsetY += current.Y - _lastPanPoint.Y;
        _lastPanPoint = current;
        ConstrainOffsets(RenderSize);
        UpdateScrollBars(RenderSize);
        InvalidateVisual();
        e.Handled = true;
    }

    private void OnPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (_isDraggingScaleBar)
        {
            UpdateScaleBarDrag(e.GetPosition(this));
            EndScaleBarDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingRectangleHandle)
        {
            UpdateRectangleHandle(e.GetPosition(this));
            EndRectangleHandleDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingPolylineNode)
        {
            UpdateDraggedPolylineNode(e.GetPosition(this));
            EndPolylineNodeDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingFreeContourNode)
        {
            UpdateDraggedFreeContourNode(e.GetPosition(this));
            EndFreeContourNodeDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingEllipseHandle)
        {
            UpdateSelectedEllipseHandle(e.GetPosition(this));
            EndSelectedEllipseHandleDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingCircleHandle)
        {
            UpdateSelectedCircleHandle(e.GetPosition(this));
            EndSelectedCircleHandleDrag();
            e.Handled = true;
            return;
        }
        if (_isDraggingLineHandle)
        {
            UpdateSelectedLineHandle(e.GetPosition(this));
            EndSelectedLineHandleDrag();
            e.Handled = true;
            return;
        }
        if (_isDrawingLine)
        {
            _lineEndImage = ViewToImage(e.GetPosition(this));
            CompleteLine();
            e.Handled = true;
            return;
        }
        if (!_isPanning) return;
        EndPanning();
        e.Handled = true;
    }

    private void ClearSelection()
    {
        SelectedLineId = null;
        SelectedCircleId = null;
        SelectedEllipseId = null;
        SelectedFreeContourId = null;
        SelectedRectangleId = null;
        SelectedPolylineId = null;
        ScaleBarSelected = false;
    }

    private void AddCircleConstructionPoint(Point point)
    {
        _circleConstructionError = null;
        _pendingCirclePoints.Add(point);
        if (_pendingCirclePoints.Count < 3)
        {
            InvalidateVisual();
            return;
        }

        Point first = _pendingCirclePoints[0];
        Point second = _pendingCirclePoints[1];
        Point third = _pendingCirclePoints[2];
        _pendingCirclePoints.Clear();
        if (!TryCircumcircle(first, second, third, out Point center, out double radius))
        {
            _circleConstructionError = "Три точки окружности не должны лежать на одной прямой.";
            InvalidateVisual();
            return;
        }

        CircleMeasurements?.Add(new CircleMeasurement(
            Guid.NewGuid(),
            center.X / _imageWidth,
            center.Y / _imageHeight,
            radius / _imageWidth,
            radius * MicrometersPerPixel));
        InvalidateVisual();
    }

    private void AddEllipseConstructionPoint(Point point)
    {
        _ellipseConstructionError = null;
        _pendingEllipsePoints.Add(point);
        if (_pendingEllipsePoints.Count < 5)
        {
            InvalidateVisual();
            return;
        }

        var points = _pendingEllipsePoints.ToArray();
        _pendingEllipsePoints.Clear();
        if (!TryFitEllipse(points, out Point center, out double axis1, out double axis2, out double angle))
        {
            _ellipseConstructionError = "Эти пять точек не задают невырожденный эллипс.";
            InvalidateVisual();
            return;
        }

        EllipseMeasurements?.Add(new EllipseMeasurement(
            Guid.NewGuid(), center.X / _imageWidth, center.Y / _imageHeight,
            axis1 / _imageWidth, axis2 / _imageWidth, angle,
            axis1 * MicrometersPerPixel, axis2 * MicrometersPerPixel));
        InvalidateVisual();
    }

    private void AddRectangleConstructionPoint(Point point)
    {
        _rectangleConstructionError = null;
        if (_pendingRectangleFirstPoint is not { } first)
        {
            _pendingRectangleFirstPoint = point;
            InvalidateVisual();
            return;
        }

        double width = Math.Abs(point.X - first.X);
        double height = Math.Abs(point.Y - first.Y);
        _pendingRectangleFirstPoint = null;
        if (width < 1 || height < 1)
        {
            _rectangleConstructionError = "Диагональные точки должны задавать ненулевую ширину и высоту.";
            InvalidateVisual();
            return;
        }

        double centerX = (first.X + point.X) / 2;
        double centerY = (first.Y + point.Y) / 2;
        RectangleMeasurements?.Add(new RectangleMeasurement(Guid.NewGuid(),
            centerX / _imageWidth, centerY / _imageHeight,
            width / (2 * _imageWidth), height / (2 * _imageWidth), 0,
            width * MicrometersPerPixel, height * MicrometersPerPixel));
        InvalidateVisual();
    }

    private void AddPolylinePoint(Point point)
    {
        _polylineConstructionError = null;
        if (_pendingPolylinePoints.Count > 0 && (point - _pendingPolylinePoints[^1]).Length < 1) return;
        _pendingPolylinePoints.Add(point);
        InvalidateVisual();
    }

    private void CompletePolyline()
    {
        _polylineConstructionError = null;
        if (_pendingPolylinePoints.Count < 2)
        {
            _pendingPolylinePoints.Clear();
            _polylineConstructionError = "Для ломаной нужно не менее двух узлов.";
            InvalidateVisual();
            return;
        }

        Point[] points = _pendingPolylinePoints.ToArray();
        _pendingPolylinePoints.Clear();
        double lengthPixels = CalculatePolylineLength(points);
        if (!double.IsFinite(lengthPixels) || lengthPixels < 1)
        {
            _polylineConstructionError = "Длина ломаной должна быть больше нуля.";
            InvalidateVisual();
            return;
        }
        Point[] normalized = points.Select(point => new Point(point.X / _imageWidth, point.Y / _imageHeight)).ToArray();
        PolylineMeasurements?.Add(new PolylineMeasurement(Guid.NewGuid(), normalized,
            lengthPixels * MicrometersPerPixel));
        InvalidateVisual();
    }

    private double CalculatePolylineLength(IReadOnlyList<Point> points)
    {
        double length = 0;
        for (int i = 1; i < points.Count; i++) length += (points[i] - points[i - 1]).Length;
        return length;
    }

    private void AddFreeContourPoint(Point point)
    {
        _freeContourConstructionError = null;
        _pendingFreeContourPoints.Add(point);
        InvalidateVisual();
    }

    private void CompleteFreeContour()
    {
        _freeContourConstructionError = null;
        if (_pendingFreeContourPoints.Count < 3)
        {
            _pendingFreeContourPoints.Clear();
            _freeContourConstructionError = "Для контура нужно не менее трёх точек.";
            InvalidateVisual();
            return;
        }

        Point[] points = _pendingFreeContourPoints.ToArray();
        _pendingFreeContourPoints.Clear();
        if (!TryGetSimplePolygonArea(points, out double areaPixels))
        {
            _freeContourConstructionError = "Контур должен быть замкнутым, простым и иметь ненулевую площадь.";
            InvalidateVisual();
            return;
        }

        var normalized = points.Select(point => new Point(point.X / _imageWidth, point.Y / _imageHeight)).ToArray();
        var contour = new FreeContourMeasurement(Guid.NewGuid(), normalized,
            areaPixels * MicrometersPerPixel * MicrometersPerPixel);
        FreeContourMeasurements?.Add(contour);
        InvalidateVisual();
    }

    private static bool TryGetSimplePolygonArea(IReadOnlyList<Point> points, out double area)
    {
        area = 0;
        if (points.Count < 3) return false;
        for (int i = 0; i < points.Count; i++)
        {
            Point next = points[(i + 1) % points.Count];
            if ((next - points[i]).Length < 1) return false;
        }

        for (int first = 0; first < points.Count; first++)
        {
            Point firstEnd = points[(first + 1) % points.Count];
            for (int second = first + 1; second < points.Count; second++)
            {
                if (second == first || second == (first + 1) % points.Count ||
                    first == (second + 1) % points.Count) continue;
                Point secondEnd = points[(second + 1) % points.Count];
                if (SegmentsIntersect(points[first], firstEnd, points[second], secondEnd)) return false;
            }
        }

        double twiceArea = 0;
        for (int i = 0; i < points.Count; i++)
        {
            Point current = points[i];
            Point next = points[(i + 1) % points.Count];
            twiceArea += current.X * next.Y - next.X * current.Y;
        }
        area = Math.Abs(twiceArea) / 2;
        return double.IsFinite(area) && area >= 0.5;
    }

    private static bool SegmentsIntersect(Point a, Point b, Point c, Point d)
    {
        static double Orientation(Point first, Point second, Point third) =>
            (second.X - first.X) * (third.Y - first.Y) - (second.Y - first.Y) * (third.X - first.X);
        static bool OnSegment(Point first, Point second, Point point, double epsilon) =>
            point.X >= Math.Min(first.X, second.X) - epsilon && point.X <= Math.Max(first.X, second.X) + epsilon &&
            point.Y >= Math.Min(first.Y, second.Y) - epsilon && point.Y <= Math.Max(first.Y, second.Y) + epsilon;

        double epsilon = 1e-8;
        double o1 = Orientation(a, b, c);
        double o2 = Orientation(a, b, d);
        double o3 = Orientation(c, d, a);
        double o4 = Orientation(c, d, b);
        if (((o1 > epsilon && o2 < -epsilon) || (o1 < -epsilon && o2 > epsilon)) &&
            ((o3 > epsilon && o4 < -epsilon) || (o3 < -epsilon && o4 > epsilon))) return true;
        return Math.Abs(o1) <= epsilon && OnSegment(a, b, c, epsilon) ||
               Math.Abs(o2) <= epsilon && OnSegment(a, b, d, epsilon) ||
               Math.Abs(o3) <= epsilon && OnSegment(c, d, a, epsilon) ||
               Math.Abs(o4) <= epsilon && OnSegment(c, d, b, epsilon);
    }

    private static bool TryFitEllipse(IReadOnlyList<Point> points, out Point center,
        out double axis1, out double axis2, out double angle)
    {
        center = default;
        axis1 = axis2 = angle = 0;
        if (points.Count != 5 || points.Any(point => !double.IsFinite(point.X) || !double.IsFinite(point.Y)))
            return false;

        double meanX = points.Average(point => point.X);
        double meanY = points.Average(point => point.Y);
        double normalization = points.Max(point => Math.Sqrt(
            (point.X - meanX) * (point.X - meanX) + (point.Y - meanY) * (point.Y - meanY)));
        if (!double.IsFinite(normalization) || normalization < 1) return false;

        // Five generic points constrain the five degrees of freedom of a conic (up to scale).
        // Center and scale the coordinates first to keep the null-space solve numerically stable.
        var matrix = new double[5, 6];
        for (int row = 0; row < 5; row++)
        {
            double x = (points[row].X - meanX) / normalization;
            double y = (points[row].Y - meanY) / normalization;
            matrix[row, 0] = x * x;
            matrix[row, 1] = x * y;
            matrix[row, 2] = y * y;
            matrix[row, 3] = x;
            matrix[row, 4] = y;
            matrix[row, 5] = 1;
        }

        var pivotColumns = new List<int>(5);
        int pivotRow = 0;
        for (int column = 0; column < 6 && pivotRow < 5; column++)
        {
            int bestRow = pivotRow;
            for (int row = pivotRow + 1; row < 5; row++)
                if (Math.Abs(matrix[row, column]) > Math.Abs(matrix[bestRow, column])) bestRow = row;
            if (Math.Abs(matrix[bestRow, column]) < 1e-10) continue;

            if (bestRow != pivotRow)
                for (int j = 0; j < 6; j++)
                    (matrix[pivotRow, j], matrix[bestRow, j]) = (matrix[bestRow, j], matrix[pivotRow, j]);

            double pivot = matrix[pivotRow, column];
            for (int j = column; j < 6; j++) matrix[pivotRow, j] /= pivot;
            for (int row = 0; row < 5; row++)
            {
                if (row == pivotRow) continue;
                double factor = matrix[row, column];
                for (int j = column; j < 6; j++) matrix[row, j] -= factor * matrix[pivotRow, j];
            }
            pivotColumns.Add(column);
            pivotRow++;
        }
        if (pivotRow != 5) return false;

        int freeColumn = Enumerable.Range(0, 6).FirstOrDefault(column => !pivotColumns.Contains(column), -1);
        if (freeColumn < 0) return false;
        var coefficients = new double[6];
        coefficients[freeColumn] = 1;
        for (int row = 0; row < 5; row++)
            coefficients[pivotColumns[row]] = -matrix[row, freeColumn];

        double a = coefficients[0];
        double b = coefficients[1];
        double c = coefficients[2];
        double d = coefficients[3];
        double e = coefficients[4];
        double f = coefficients[5];
        double qxy = b / 2;
        double determinant = a * c - qxy * qxy;
        if (!double.IsFinite(determinant) || Math.Abs(determinant) < 1e-12) return false;

        double rhsX = -d / 2;
        double rhsY = -e / 2;
        double centerXNormalized = (rhsX * c - qxy * rhsY) / determinant;
        double centerYNormalized = (a * rhsY - qxy * rhsX) / determinant;
        double constantAtCenter = a * centerXNormalized * centerXNormalized
            + b * centerXNormalized * centerYNormalized + c * centerYNormalized * centerYNormalized
            + d * centerXNormalized + e * centerYNormalized + f;
        double k = -constantAtCenter;

        double discriminant = Math.Sqrt(Math.Max(0, (a - c) * (a - c) + b * b));
        double lambdaSmall = (a + c - discriminant) / 2;
        double lambdaLarge = (a + c + discriminant) / 2;
        if (!double.IsFinite(k) || !double.IsFinite(lambdaSmall) || !double.IsFinite(lambdaLarge) ||
            Math.Abs(lambdaSmall) < 1e-12 || Math.Abs(lambdaLarge) < 1e-12 ||
            k / lambdaSmall <= 0 || k / lambdaLarge <= 0)
            return false;

        double radiusForLambdaSmall = normalization * Math.Sqrt(k / lambdaSmall);
        double radiusForLambdaLarge = normalization * Math.Sqrt(k / lambdaLarge);
        angle = 0.5 * Math.Atan2(b, a - c) + Math.PI / 2;
        if (radiusForLambdaSmall >= radiusForLambdaLarge)
        {
            axis1 = radiusForLambdaSmall;
            axis2 = radiusForLambdaLarge;
        }
        else
        {
            axis1 = radiusForLambdaLarge;
            axis2 = radiusForLambdaSmall;
            angle += Math.PI / 2;
        }
        center = new Point(meanX + normalization * centerXNormalized,
            meanY + normalization * centerYNormalized);
        return double.IsFinite(center.X) && double.IsFinite(center.Y) &&
            double.IsFinite(axis1) && double.IsFinite(axis2) && axis1 >= 1 && axis2 >= 1;
    }

    private static bool TryCircumcircle(Point first, Point second, Point third, out Point center, out double radius)
    {
        double areaTwice = (second.X - first.X) * (third.Y - first.Y)
            - (second.Y - first.Y) * (third.X - first.X);
        double scale = Math.Max((second - first).Length,
            Math.Max((third - first).Length, (third - second).Length));
        if (scale < 1 || Math.Abs(areaTwice) < scale * scale * 1e-5)
        {
            center = default;
            radius = 0;
            return false;
        }

        double firstNorm = first.X * first.X + first.Y * first.Y;
        double secondNorm = second.X * second.X + second.Y * second.Y;
        double thirdNorm = third.X * third.X + third.Y * third.Y;
        double denominator = 2 * (first.X * (second.Y - third.Y)
            + second.X * (third.Y - first.Y)
            + third.X * (first.Y - second.Y));
        if (Math.Abs(denominator) < 1e-10)
        {
            center = default;
            radius = 0;
            return false;
        }

        double centerX = (firstNorm * (second.Y - third.Y)
            + secondNorm * (third.Y - first.Y)
            + thirdNorm * (first.Y - second.Y)) / denominator;
        double centerY = (firstNorm * (third.X - second.X)
            + secondNorm * (first.X - third.X)
            + thirdNorm * (second.X - first.X)) / denominator;
        center = new Point(centerX, centerY);
        radius = (center - first).Length;
        return double.IsFinite(centerX) && double.IsFinite(centerY) && double.IsFinite(radius) && radius >= 1;
    }

    private CircleMeasurement? FindCircleAt(Point viewPoint)
    {
        if (CircleMeasurements is null) return null;
        const double hitTolerance = 9;
        for (int i = CircleMeasurements.Count - 1; i >= 0; i--)
        {
            var circle = CircleMeasurements[i];
            Point center = ImageToView(new Point(circle.CenterX * _imageWidth, circle.CenterY * _imageHeight));
            double radius = circle.RadiusFraction * _imageWidth * _scale;
            if (Math.Abs((viewPoint - center).Length - radius) <= hitTolerance) return circle;
        }
        return null;
    }

    private CircleHandle? FindSelectedCircleHandleAt(Point viewPoint)
    {
        if (SelectedCircleId is not { } selectedId || CircleMeasurements is null) return null;
        var circle = CircleMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (circle is null) return null;
        Point center = ImageToView(new Point(circle.CenterX * _imageWidth, circle.CenterY * _imageHeight));
        double radius = circle.RadiusFraction * _imageWidth * _scale;
        const double hitRadius = 11;
        if ((viewPoint - center).Length <= hitRadius) return CircleHandle.Center;
        if ((viewPoint - new Point(center.X, center.Y - radius)).Length <= hitRadius) return CircleHandle.Top;
        if ((viewPoint - new Point(center.X + radius, center.Y)).Length <= hitRadius) return CircleHandle.Right;
        if ((viewPoint - new Point(center.X, center.Y + radius)).Length <= hitRadius) return CircleHandle.Bottom;
        if ((viewPoint - new Point(center.X - radius, center.Y)).Length <= hitRadius) return CircleHandle.Left;
        return null;
    }

    private void BeginSelectedCircleHandleDrag(CircleHandle handle, Point viewPoint)
    {
        if (SelectedCircleId is not { } selectedId || CircleMeasurements is null ||
            !Mouse.Capture(this, CaptureMode.Element)) return;
        var circle = CircleMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (circle is null)
        {
            Mouse.Capture(null);
            return;
        }
        _draggedCircleId = selectedId;
        _draggedCircleHandle = handle;
        _circleDragAnchor = ViewToImage(viewPoint);
        _circleOriginalCenter = new Point(circle.CenterX * _imageWidth, circle.CenterY * _imageHeight);
        _circleOriginalRadius = circle.RadiusFraction * _imageWidth;
        _isDraggingCircleHandle = true;
        Cursor = Cursors.SizeAll;
    }

    private void UpdateSelectedCircleHandle(Point viewPoint)
    {
        if (_draggedCircleId is not { } id || CircleMeasurements is not { } circles) return;
        int index = -1;
        for (int i = 0; i < circles.Count; i++)
            if (circles[i].Id == id) { index = i; break; }
        if (index < 0) return;

        var circle = circles[index];
        Point center = _circleOriginalCenter;
        double radius = _circleOriginalRadius;
        Point moving = ViewToImage(viewPoint);
        if (_draggedCircleHandle == CircleHandle.Center)
        {
            Vector delta = moving - _circleDragAnchor;
            center = new Point(
                Math.Clamp(_circleOriginalCenter.X + delta.X, 0, _imageWidth),
                Math.Clamp(_circleOriginalCenter.Y + delta.Y, 0, _imageHeight));
        }
        else
        {
            radius = Math.Max(1, (moving - _circleOriginalCenter).Length);
        }

        circles[index] = circle with
        {
            CenterX = center.X / _imageWidth,
            CenterY = center.Y / _imageHeight,
            RadiusFraction = radius / _imageWidth,
            RadiusMicrometers = radius * MicrometersPerPixel,
        };
    }

    private void EndSelectedCircleHandleDrag()
    {
        _isDraggingCircleHandle = false;
        _draggedCircleId = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode || IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
    }

    private RectangleMeasurement? FindRectangleAt(Point viewPoint)
    {
        if (RectangleMeasurements is null) return null;
        const double tolerance = 9;
        for (int i = RectangleMeasurements.Count - 1; i >= 0; i--)
        {
            var rectangle = RectangleMeasurements[i];
            Point center = ImageToView(new Point(rectangle.CenterX * _imageWidth, rectangle.CenterY * _imageHeight));
            Vector delta = viewPoint - center;
            double cosine = Math.Cos(rectangle.AngleRadians);
            double sine = Math.Sin(rectangle.AngleRadians);
            double localX = delta.X * cosine + delta.Y * sine;
            double localY = -delta.X * sine + delta.Y * cosine;
            double halfWidth = rectangle.HalfWidthFraction * _imageWidth * _scale;
            double halfHeight = rectangle.HalfHeightFraction * _imageWidth * _scale;
            if (Math.Abs(localX) <= halfWidth + tolerance && Math.Abs(localY) <= halfHeight + tolerance)
                return rectangle;
        }
        return null;
    }

    private RectangleHandle? FindSelectedRectangleHandleAt(Point viewPoint)
    {
        if (SelectedRectangleId is not { } selectedId || RectangleMeasurements is null) return null;
        var rectangle = RectangleMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (rectangle is null) return null;
        Point center = ImageToView(new Point(rectangle.CenterX * _imageWidth, rectangle.CenterY * _imageHeight));
        double halfWidth = rectangle.HalfWidthFraction * _imageWidth * _scale;
        double halfHeight = rectangle.HalfHeightFraction * _imageWidth * _scale;
        double cosine = Math.Cos(rectangle.AngleRadians);
        double sine = Math.Sin(rectangle.AngleRadians);
        Point axis1Positive = new(center.X + cosine * halfWidth, center.Y + sine * halfWidth);
        Point axis1Negative = new(center.X - cosine * halfWidth, center.Y - sine * halfWidth);
        Point axis2Positive = new(center.X - sine * halfHeight, center.Y + cosine * halfHeight);
        Point axis2Negative = new(center.X + sine * halfHeight, center.Y - cosine * halfHeight);
        const double hitRadius = 11;
        if ((viewPoint - axis1Positive).Length <= hitRadius) return RectangleHandle.Axis1Positive;
        if ((viewPoint - axis1Negative).Length <= hitRadius) return RectangleHandle.Axis1Negative;
        if ((viewPoint - axis2Positive).Length <= hitRadius) return RectangleHandle.Axis2Positive;
        if ((viewPoint - axis2Negative).Length <= hitRadius) return RectangleHandle.Axis2Negative;
        if ((viewPoint - center).Length <= hitRadius) return RectangleHandle.Center;
        return null;
    }

    private void BeginRectangleHandleDrag(RectangleHandle handle, Point viewPoint)
    {
        if (SelectedRectangleId is not { } selectedId || RectangleMeasurements is null ||
            !Mouse.Capture(this, CaptureMode.Element)) return;
        var rectangle = RectangleMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (rectangle is null)
        {
            Mouse.Capture(null);
            return;
        }
        _draggedRectangleId = selectedId;
        _draggedRectangleHandle = handle;
        _rectangleDragAnchor = ViewToImage(viewPoint);
        _rectangleOriginalCenter = new Point(rectangle.CenterX * _imageWidth, rectangle.CenterY * _imageHeight);
        _rectangleOriginalHalfWidth = rectangle.HalfWidthFraction * _imageWidth;
        _rectangleOriginalHalfHeight = rectangle.HalfHeightFraction * _imageWidth;
        _rectangleOriginalAngle = rectangle.AngleRadians;
        _isDraggingRectangleHandle = true;
        Cursor = Cursors.SizeAll;
    }

    private void UpdateRectangleHandle(Point viewPoint)
    {
        if (_draggedRectangleId is not { } id || RectangleMeasurements is not { } rectangles) return;
        int index = -1;
        for (int i = 0; i < rectangles.Count; i++)
            if (rectangles[i].Id == id) { index = i; break; }
        if (index < 0) return;
        var rectangle = rectangles[index];
        Point center = _rectangleOriginalCenter;
        double halfWidth = _rectangleOriginalHalfWidth;
        double halfHeight = _rectangleOriginalHalfHeight;
        double angle = _rectangleOriginalAngle;
        Point moving = ViewToImage(viewPoint);
        if (_draggedRectangleHandle == RectangleHandle.Center)
        {
            Vector delta = moving - _rectangleDragAnchor;
            center = new Point(Math.Clamp(_rectangleOriginalCenter.X + delta.X, 0, _imageWidth),
                Math.Clamp(_rectangleOriginalCenter.Y + delta.Y, 0, _imageHeight));
        }
        else
        {
            bool axis1Handle = _draggedRectangleHandle is RectangleHandle.Axis1Positive or RectangleHandle.Axis1Negative;
            bool negativeEnd = _draggedRectangleHandle is RectangleHandle.Axis1Negative or RectangleHandle.Axis2Negative;
            double baseAngle = _rectangleOriginalAngle + (axis1Handle ? 0 : Math.PI / 2);
            Vector along = new(Math.Cos(baseAngle), Math.Sin(baseAngle));
            Vector perpendicular = new(-along.Y, along.X);
            Vector pointerDelta = moving - _rectangleDragAnchor;
            double sign = negativeEnd ? -1 : 1;
            double parallelMotion = sign * Vector.Multiply(pointerDelta, along);
            double perpendicularMotion = sign * Vector.Multiply(pointerDelta, perpendicular);
            double oldHalfSize = axis1Handle ? _rectangleOriginalHalfWidth : _rectangleOriginalHalfHeight;
            double newHalfSize = Math.Max(0.5, oldHalfSize + parallelMotion);
            angle = _rectangleOriginalAngle + Math.Atan2(perpendicularMotion, newHalfSize);
            if (axis1Handle) halfWidth = newHalfSize;
            else halfHeight = newHalfSize;
        }
        rectangles[index] = rectangle with
        {
            CenterX = center.X / _imageWidth,
            CenterY = center.Y / _imageHeight,
            HalfWidthFraction = halfWidth / _imageWidth,
            HalfHeightFraction = halfHeight / _imageWidth,
            AngleRadians = angle,
            WidthMicrometers = 2 * halfWidth * MicrometersPerPixel,
            HeightMicrometers = 2 * halfHeight * MicrometersPerPixel,
        };
    }

    private void EndRectangleHandleDrag()
    {
        _isDraggingRectangleHandle = false;
        _draggedRectangleId = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode ||
            IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
    }

    private PolylineMeasurement? FindPolylineAt(Point viewPoint)
    {
        if (PolylineMeasurements is null) return null;
        const double tolerance = 9;
        for (int i = PolylineMeasurements.Count - 1; i >= 0; i--)
        {
            var polyline = PolylineMeasurements[i];
            for (int j = 1; j < polyline.Vertices.Length; j++)
            {
                Point start = ImageToView(new Point(polyline.Vertices[j - 1].X * _imageWidth,
                    polyline.Vertices[j - 1].Y * _imageHeight));
                Point end = ImageToView(new Point(polyline.Vertices[j].X * _imageWidth,
                    polyline.Vertices[j].Y * _imageHeight));
                Vector segment = end - start;
                double lengthSquared = segment.LengthSquared;
                double t = lengthSquared <= 0 ? 0 : Math.Clamp(Vector.Multiply(viewPoint - start, segment) / lengthSquared, 0, 1);
                if ((viewPoint - (start + t * segment)).Length <= tolerance) return polyline;
            }
        }
        return null;
    }

    private int? FindSelectedPolylineNodeAt(Point viewPoint)
    {
        if (SelectedPolylineId is not { } selectedId || PolylineMeasurements is null) return null;
        var polyline = PolylineMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (polyline is null) return null;
        const double hitRadius = 11;
        for (int i = 0; i < polyline.Vertices.Length; i++)
        {
            Point node = ImageToView(new Point(polyline.Vertices[i].X * _imageWidth,
                polyline.Vertices[i].Y * _imageHeight));
            if ((viewPoint - node).Length <= hitRadius) return i;
        }
        return null;
    }

    private void BeginPolylineNodeDrag(int nodeIndex)
    {
        if (SelectedPolylineId is not { } selectedId || PolylineMeasurements is null ||
            !Mouse.Capture(this, CaptureMode.Element)) return;
        var polyline = PolylineMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (polyline is null || nodeIndex < 0 || nodeIndex >= polyline.Vertices.Length)
        {
            Mouse.Capture(null);
            return;
        }
        _draggedPolylineId = selectedId;
        _draggedPolylineNodeIndex = nodeIndex;
        _isDraggingPolylineNode = true;
        Cursor = Cursors.SizeAll;
    }

    private void UpdateDraggedPolylineNode(Point viewPoint)
    {
        if (_draggedPolylineId is not { } id || PolylineMeasurements is not { } polylines) return;
        int index = -1;
        for (int i = 0; i < polylines.Count; i++)
            if (polylines[i].Id == id) { index = i; break; }
        if (index < 0) return;
        var polyline = polylines[index];
        if (_draggedPolylineNodeIndex < 0 || _draggedPolylineNodeIndex >= polyline.Vertices.Length) return;
        Point[] points = polyline.Vertices.Select(point => new Point(point.X * _imageWidth,
            point.Y * _imageHeight)).ToArray();
        points[_draggedPolylineNodeIndex] = ViewToImage(viewPoint);
        double lengthPixels = CalculatePolylineLength(points);
        if (!double.IsFinite(lengthPixels) || lengthPixels <= 0) return;
        Point[] normalized = points.Select(point => new Point(point.X / _imageWidth,
            point.Y / _imageHeight)).ToArray();
        polylines[index] = polyline with
        {
            Vertices = normalized,
            LengthMicrometers = lengthPixels * MicrometersPerPixel,
        };
    }

    private void EndPolylineNodeDrag()
    {
        _isDraggingPolylineNode = false;
        _draggedPolylineId = null;
        _draggedPolylineNodeIndex = -1;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode ||
            IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
    }

    private FreeContourMeasurement? FindFreeContourAt(Point viewPoint)
    {
        if (FreeContourMeasurements is null) return null;
        const double hitTolerance = 9;
        for (int index = FreeContourMeasurements.Count - 1; index >= 0; index--)
        {
            var contour = FreeContourMeasurements[index];
            if (contour.Vertices.Length < 3) continue;
            Point[] points = contour.Vertices.Select(point =>
                ImageToView(new Point(point.X * _imageWidth, point.Y * _imageHeight))).ToArray();
            bool hitEdge = false;
            for (int i = 0; i < points.Length; i++)
            {
                Point start = points[i];
                Point end = points[(i + 1) % points.Length];
                Vector segment = end - start;
                double lengthSquared = segment.LengthSquared;
                double t = lengthSquared <= 0 ? 0 : Math.Clamp(Vector.Multiply(viewPoint - start, segment) / lengthSquared, 0, 1);
                if ((viewPoint - (start + t * segment)).Length <= hitTolerance)
                {
                    hitEdge = true;
                    break;
                }
            }
            if (hitEdge || IsPointInsidePolygon(viewPoint, points)) return contour;
        }
        return null;
    }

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

    private int? FindSelectedFreeContourNodeAt(Point viewPoint)
    {
        if (SelectedFreeContourId is not { } selectedId || FreeContourMeasurements is null) return null;
        var contour = FreeContourMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (contour is null) return null;
        const double hitRadius = 11;
        for (int i = 0; i < contour.Vertices.Length; i++)
        {
            Point node = ImageToView(new Point(contour.Vertices[i].X * _imageWidth,
                contour.Vertices[i].Y * _imageHeight));
            if ((viewPoint - node).Length <= hitRadius) return i;
        }
        return null;
    }

    private void BeginFreeContourNodeDrag(int nodeIndex)
    {
        if (SelectedFreeContourId is not { } selectedId || FreeContourMeasurements is null ||
            !Mouse.Capture(this, CaptureMode.Element)) return;
        var contour = FreeContourMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (contour is null || nodeIndex < 0 || nodeIndex >= contour.Vertices.Length)
        {
            Mouse.Capture(null);
            return;
        }
        _draggedFreeContourId = selectedId;
        _draggedFreeContourNodeIndex = nodeIndex;
        _isDraggingFreeContourNode = true;
        Cursor = Cursors.SizeAll;
    }

    private void UpdateDraggedFreeContourNode(Point viewPoint)
    {
        if (_draggedFreeContourId is not { } id || FreeContourMeasurements is not { } contours) return;
        int contourIndex = -1;
        for (int i = 0; i < contours.Count; i++)
            if (contours[i].Id == id) { contourIndex = i; break; }
        if (contourIndex < 0) return;
        var contour = contours[contourIndex];
        if (_draggedFreeContourNodeIndex < 0 || _draggedFreeContourNodeIndex >= contour.Vertices.Length) return;

        Point[] imagePoints = contour.Vertices.Select(point =>
            new Point(point.X * _imageWidth, point.Y * _imageHeight)).ToArray();
        imagePoints[_draggedFreeContourNodeIndex] = ViewToImage(viewPoint);
        if (!TryGetSimplePolygonArea(imagePoints, out double areaPixels)) return;
        Point[] normalizedPoints = imagePoints.Select(point =>
            new Point(point.X / _imageWidth, point.Y / _imageHeight)).ToArray();
        contours[contourIndex] = contour with
        {
            Vertices = normalizedPoints,
            AreaMicrometersSquared = areaPixels * MicrometersPerPixel * MicrometersPerPixel,
        };
    }

    private void EndFreeContourNodeDrag()
    {
        _isDraggingFreeContourNode = false;
        _draggedFreeContourId = null;
        _draggedFreeContourNodeIndex = -1;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode || IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
    }

    private EllipseMeasurement? FindEllipseAt(Point viewPoint)
    {
        if (EllipseMeasurements is null) return null;
        const double hitTolerance = 9;
        for (int i = EllipseMeasurements.Count - 1; i >= 0; i--)
        {
            var ellipse = EllipseMeasurements[i];
            Point center = ImageToView(new Point(ellipse.CenterX * _imageWidth, ellipse.CenterY * _imageHeight));
            double axis1 = ellipse.SemiAxis1Fraction * _imageWidth * _scale;
            double axis2 = ellipse.SemiAxis2Fraction * _imageWidth * _scale;
            double cosine = Math.Cos(ellipse.AngleRadians);
            double sine = Math.Sin(ellipse.AngleRadians);
            Vector delta = viewPoint - center;
            double localX = delta.X * cosine + delta.Y * sine;
            double localY = -delta.X * sine + delta.Y * cosine;
            double normalized = Math.Sqrt(localX * localX / (axis1 * axis1) + localY * localY / (axis2 * axis2));
            double tolerance = hitTolerance / Math.Max(1, Math.Min(axis1, axis2));
            if (Math.Abs(normalized - 1) <= tolerance) return ellipse;
        }
        return null;
    }

    private EllipseHandle? FindSelectedEllipseHandleAt(Point viewPoint)
    {
        if (SelectedEllipseId is not { } selectedId || EllipseMeasurements is null) return null;
        var ellipse = EllipseMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (ellipse is null) return null;
        Point center = ImageToView(new Point(ellipse.CenterX * _imageWidth, ellipse.CenterY * _imageHeight));
        double axis1 = ellipse.SemiAxis1Fraction * _imageWidth * _scale;
        double axis2 = ellipse.SemiAxis2Fraction * _imageWidth * _scale;
        double cosine = Math.Cos(ellipse.AngleRadians);
        double sine = Math.Sin(ellipse.AngleRadians);
        Point axis1Positive = new(center.X + cosine * axis1, center.Y + sine * axis1);
        Point axis1Negative = new(center.X - cosine * axis1, center.Y - sine * axis1);
        Point axis2Positive = new(center.X - sine * axis2, center.Y + cosine * axis2);
        Point axis2Negative = new(center.X + sine * axis2, center.Y - cosine * axis2);
        const double hitRadius = 11;
        if ((viewPoint - axis1Positive).Length <= hitRadius) return EllipseHandle.Axis1Positive;
        if ((viewPoint - axis1Negative).Length <= hitRadius) return EllipseHandle.Axis1Negative;
        if ((viewPoint - axis2Positive).Length <= hitRadius) return EllipseHandle.Axis2Positive;
        if ((viewPoint - axis2Negative).Length <= hitRadius) return EllipseHandle.Axis2Negative;
        if ((viewPoint - center).Length <= hitRadius) return EllipseHandle.Center;
        return null;
    }

    private void BeginSelectedEllipseHandleDrag(EllipseHandle handle, Point viewPoint)
    {
        if (SelectedEllipseId is not { } selectedId || EllipseMeasurements is null ||
            !Mouse.Capture(this, CaptureMode.Element)) return;
        var ellipse = EllipseMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (ellipse is null)
        {
            Mouse.Capture(null);
            return;
        }
        _draggedEllipseId = selectedId;
        _draggedEllipseHandle = handle;
        _ellipseDragAnchor = ViewToImage(viewPoint);
        _ellipseOriginalCenter = new Point(ellipse.CenterX * _imageWidth, ellipse.CenterY * _imageHeight);
        _ellipseOriginalAxis1 = ellipse.SemiAxis1Fraction * _imageWidth;
        _ellipseOriginalAxis2 = ellipse.SemiAxis2Fraction * _imageWidth;
        _ellipseOriginalAngle = ellipse.AngleRadians;
        _isDraggingEllipseHandle = true;
        Cursor = Cursors.SizeAll;
    }

    private void UpdateSelectedEllipseHandle(Point viewPoint)
    {
        if (_draggedEllipseId is not { } id || EllipseMeasurements is not { } ellipses) return;
        int index = -1;
        for (int i = 0; i < ellipses.Count; i++)
            if (ellipses[i].Id == id) { index = i; break; }
        if (index < 0) return;

        var ellipse = ellipses[index];
        Point center = _ellipseOriginalCenter;
        double axis1 = _ellipseOriginalAxis1;
        double axis2 = _ellipseOriginalAxis2;
        double angle = _ellipseOriginalAngle;
        Point moving = ViewToImage(viewPoint);
        if (_draggedEllipseHandle == EllipseHandle.Center)
        {
            Vector delta = moving - _ellipseDragAnchor;
            center = new Point(
                Math.Clamp(_ellipseOriginalCenter.X + delta.X, 0, _imageWidth),
                Math.Clamp(_ellipseOriginalCenter.Y + delta.Y, 0, _imageHeight));
        }
        else
        {
            bool axis1Handle = _draggedEllipseHandle is EllipseHandle.Axis1Positive or EllipseHandle.Axis1Negative;
            bool negativeEnd = _draggedEllipseHandle is EllipseHandle.Axis1Negative or EllipseHandle.Axis2Negative;
            double baseAngle = _ellipseOriginalAngle + (axis1Handle ? 0 : Math.PI / 2);
            Vector along = new(Math.Cos(baseAngle), Math.Sin(baseAngle));
            Vector perpendicular = new(-along.Y, along.X);
            Vector pointerDelta = moving - _ellipseDragAnchor;
            double directionSign = negativeEnd ? -1 : 1;
            double parallelMotion = directionSign * Vector.Multiply(pointerDelta, along);
            double perpendicularMotion = directionSign * Vector.Multiply(pointerDelta, perpendicular);
            double oldLength = axis1Handle ? _ellipseOriginalAxis1 : _ellipseOriginalAxis2;
            double newLength = Math.Max(1, oldLength + parallelMotion);
            double rotation = Math.Atan2(perpendicularMotion, newLength);
            angle = _ellipseOriginalAngle + rotation;
            if (axis1Handle) axis1 = newLength;
            else axis2 = newLength;
        }

        ellipses[index] = ellipse with
        {
            CenterX = center.X / _imageWidth,
            CenterY = center.Y / _imageHeight,
            SemiAxis1Fraction = axis1 / _imageWidth,
            SemiAxis2Fraction = axis2 / _imageWidth,
            AngleRadians = angle,
            SemiAxis1Micrometers = axis1 * MicrometersPerPixel,
            SemiAxis2Micrometers = axis2 * MicrometersPerPixel,
        };
    }

    private void EndSelectedEllipseHandleDrag()
    {
        _isDraggingEllipseHandle = false;
        _draggedEllipseId = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode || IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
    }

    private LineMeasurement? FindLineAt(Point viewPoint)
    {
        if (LineMeasurements is null) return null;
        const double hitTolerance = 8;
        for (int i = LineMeasurements.Count - 1; i >= 0; i--)
        {
            var line = LineMeasurements[i];
            Point start = ImageToView(new Point(line.StartX * _imageWidth, line.StartY * _imageHeight));
            Point end = ImageToView(new Point(line.EndX * _imageWidth, line.EndY * _imageHeight));
            Vector segment = end - start;
            double lengthSquared = segment.LengthSquared;
            double t = lengthSquared <= 0 ? 0 : Math.Clamp(Vector.Multiply(viewPoint - start, segment) / lengthSquared, 0, 1);
            Point closest = start + t * segment;
            if ((viewPoint - closest).Length <= hitTolerance) return line;
        }
        return null;
    }

    private LineHandle? FindSelectedHandleAt(Point viewPoint)
    {
        if (SelectedLineId is not { } selectedId || LineMeasurements is null) return null;
        var line = LineMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (line is null) return null;
        Point start = ImageToView(new Point(line.StartX * _imageWidth, line.StartY * _imageHeight));
        Point end = ImageToView(new Point(line.EndX * _imageWidth, line.EndY * _imageHeight));
        Point center = new((start.X + end.X) / 2, (start.Y + end.Y) / 2);
        const double hitRadius = 11;
        if ((viewPoint - center).Length <= hitRadius) return LineHandle.Center;
        if ((viewPoint - start).Length <= hitRadius) return LineHandle.Start;
        if ((viewPoint - end).Length <= hitRadius) return LineHandle.End;
        return null;
    }

    private void BeginSelectedHandleDrag(LineHandle handle, Point viewPoint)
    {
        if (SelectedLineId is not { } selectedId || LineMeasurements is null ||
            !Mouse.Capture(this, CaptureMode.Element)) return;
        var line = LineMeasurements.FirstOrDefault(item => item.Id == selectedId);
        if (line is null)
        {
            Mouse.Capture(null);
            return;
        }
        _draggedLineId = selectedId;
        _draggedHandle = handle;
        _dragAnchorImage = ViewToImage(viewPoint);
        _dragOriginalStartImage = new Point(line.StartX * _imageWidth, line.StartY * _imageHeight);
        _dragOriginalEndImage = new Point(line.EndX * _imageWidth, line.EndY * _imageHeight);
        _isDraggingLineHandle = true;
        Cursor = Cursors.SizeAll;
    }

    private void UpdateSelectedLineHandle(Point viewPoint)
    {
        if (_draggedLineId is not { } id || LineMeasurements is not { } measurements) return;
        int index = -1;
        for (int i = 0; i < measurements.Count; i++)
            if (measurements[i].Id == id) { index = i; break; }
        if (index < 0) return;

        var line = measurements[index];
        Point moving = ViewToImage(viewPoint);
        Point start = _dragOriginalStartImage;
        Point end = _dragOriginalEndImage;
        if (_draggedHandle == LineHandle.Start)
            start = moving;
        else if (_draggedHandle == LineHandle.End)
            end = moving;
        else
        {
            Vector delta = moving - _dragAnchorImage;
            double minDx = -Math.Min(start.X, end.X);
            double maxDx = _imageWidth - Math.Max(start.X, end.X);
            double minDy = -Math.Min(start.Y, end.Y);
            double maxDy = _imageHeight - Math.Max(start.Y, end.Y);
            delta.X = Math.Clamp(delta.X, minDx, maxDx);
            delta.Y = Math.Clamp(delta.Y, minDy, maxDy);
            start += delta;
            end += delta;
        }

        measurements[index] = line with
        {
            StartX = start.X / _imageWidth,
            StartY = start.Y / _imageHeight,
            EndX = end.X / _imageWidth,
            EndY = end.Y / _imageHeight,
            DistanceMicrometers = (end - start).Length * MicrometersPerPixel,
        };
    }

    private void EndSelectedLineHandleDrag()
    {
        _isDraggingLineHandle = false;
        _draggedLineId = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode || IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
    }

    private Point ViewToImage(Point viewPoint) => new(
        Math.Clamp((viewPoint.X - _offsetX) / _scale, 0, _imageWidth),
        Math.Clamp((viewPoint.Y - _offsetY) / _scale, 0, _imageHeight));

    private void CompleteLine()
    {
        if (_isDrawingLine)
        {
            double pixelLength = (_lineEndImage - _lineStartImage).Length;
            if (pixelLength >= 1 && LineMeasurements is { } measurements)
            {
                measurements.Add(new LineMeasurement(
                    Guid.NewGuid(),
                    _lineStartImage.X / _imageWidth,
                    _lineStartImage.Y / _imageHeight,
                    _lineEndImage.X / _imageWidth,
                    _lineEndImage.Y / _imageHeight,
                    pixelLength * MicrometersPerPixel));
            }
        }
        _isDrawingLine = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode || IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
        InvalidateVisual();
    }

    private void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        _isPanning = false;
        _isDrawingLine = false;
        _isDraggingLineHandle = false;
        _isDraggingCircleHandle = false;
        _isDraggingEllipseHandle = false;
        _isDraggingFreeContourNode = false;
        _isDraggingRectangleHandle = false;
        _isDraggingPolylineNode = false;
        _isDraggingScaleBar = false;
        _draggedLineId = null;
        _draggedCircleId = null;
        _draggedEllipseId = null;
        _draggedFreeContourId = null;
        _draggedFreeContourNodeIndex = -1;
        _draggedRectangleId = null;
        _draggedPolylineId = null;
        _draggedPolylineNodeIndex = -1;
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode || IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
        InvalidateVisual();
    }

    private void EndPanning()
    {
        _isPanning = false;
        Cursor = IsLineMeasurementMode || IsCircleMeasurementMode || IsEllipseMeasurementMode || IsFreeContourMeasurementMode || IsRectangleMeasurementMode || IsPolylineMeasurementMode ? Cursors.Cross : null;
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    private bool CanPan(Size viewport) =>
        _imageWidth * _scale > viewport.Width + 0.5 || _imageHeight * _scale > viewport.Height + 0.5;

    private void ConstrainOffsets(Size viewport)
    {
        double scaledWidth = _imageWidth * _scale;
        double scaledHeight = _imageHeight * _scale;
        _offsetX = scaledWidth <= viewport.Width
            ? (viewport.Width - scaledWidth) / 2
            : Math.Clamp(_offsetX, viewport.Width - scaledWidth, 0);
        _offsetY = scaledHeight <= viewport.Height
            ? (viewport.Height - scaledHeight) / 2
            : Math.Clamp(_offsetY, viewport.Height - scaledHeight, 0);
    }

    private void UpdateScrollBars(Size viewport)
    {
        double scaledWidth = _imageWidth * _scale;
        double scaledHeight = _imageHeight * _scale;
        bool showHorizontal = scaledWidth > viewport.Width + 0.5;
        bool showVertical = scaledHeight > viewport.Height + 0.5;

        _updatingScrollBars = true;
        try
        {
            _horizontalScrollBar.Visibility = showHorizontal ? Visibility.Visible : Visibility.Collapsed;
            _verticalScrollBar.Visibility = showVertical ? Visibility.Visible : Visibility.Collapsed;

            double horizontalMin = Math.Min(0, viewport.Width - scaledWidth);
            double horizontalMax = Math.Max(0, viewport.Width - scaledWidth);
            double horizontalRange = horizontalMax - horizontalMin;
            _horizontalScrollBar.Minimum = 0;
            _horizontalScrollBar.Maximum = horizontalRange;
            _horizontalScrollBar.ViewportSize = viewport.Width;
            _horizontalScrollBar.SmallChange = 24;
            _horizontalScrollBar.LargeChange = Math.Max(1, viewport.Width * 0.9);
            _horizontalScrollBar.Value = Math.Clamp(_offsetX - horizontalMin, 0, horizontalRange);

            double verticalMin = Math.Min(0, viewport.Height - scaledHeight);
            double verticalMax = Math.Max(0, viewport.Height - scaledHeight);
            double verticalRange = verticalMax - verticalMin;
            _verticalScrollBar.Minimum = 0;
            _verticalScrollBar.Maximum = verticalRange;
            _verticalScrollBar.ViewportSize = viewport.Height;
            _verticalScrollBar.SmallChange = 24;
            _verticalScrollBar.LargeChange = Math.Max(1, viewport.Height * 0.9);
            _verticalScrollBar.Value = Math.Clamp(_offsetY - verticalMin, 0, verticalRange);
        }
        finally
        {
            _updatingScrollBars = false;
        }
        PublishViewportRect();
    }

    private void OnHorizontalScrollBarValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updatingScrollBars) return;
        double scaledWidth = _imageWidth * _scale;
        double minOffset = Math.Min(0, RenderSize.Width - scaledWidth);
        double range = Math.Max(0, scaledWidth - RenderSize.Width);
        _offsetX = minOffset + Math.Clamp(e.NewValue, 0, range);
        PublishViewportRect();
        InvalidateVisual();
    }

    private void OnVerticalScrollBarValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updatingScrollBars) return;
        double scaledHeight = _imageHeight * _scale;
        double minOffset = Math.Min(0, RenderSize.Height - scaledHeight);
        double range = Math.Max(0, scaledHeight - RenderSize.Height);
        _offsetY = minOffset + Math.Clamp(e.NewValue, 0, range);
        PublishViewportRect();
        InvalidateVisual();
    }

    private void OnLiveBitmapChanged(object? sender, EventArgs e) => InvalidateVisual();
}
