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
    private bool _isPanning;
    private Point _lastPanPoint;

    public ZoomImageView()
    {
        ClipToBounds = true;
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
        drawingContext.Pop();
    }

    private void SetSource(ImageSource? source)
    {
        if (_isPanning) EndPanning();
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
        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
        if (_horizontalScrollBar.IsMouseOver || _verticalScrollBar.IsMouseOver) return;
        if (_imageWidth <= 0 || _imageHeight <= 0 || !CanPan(RenderSize)) return;
        if (!Mouse.Capture(this, CaptureMode.Element)) return;

        _isPanning = true;
        _lastPanPoint = e.GetPosition(this);
        Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    private void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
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
        if (e.ChangedButton != MouseButton.Left || !_isPanning) return;
        EndPanning();
        e.Handled = true;
    }

    private void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        _isPanning = false;
        Cursor = null;
    }

    private void EndPanning()
    {
        _isPanning = false;
        Cursor = null;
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
