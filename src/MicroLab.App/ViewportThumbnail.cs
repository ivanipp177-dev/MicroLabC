using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MicroLab.App;

/// <summary>Миниатюра изображения с рамкой области, которая видна в главном окне.</summary>
public sealed class ViewportThumbnail : FrameworkElement
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(ImageSource), typeof(ViewportThumbnail),
        new FrameworkPropertyMetadata(null, (d, e) => ((ViewportThumbnail)d).SetSource((ImageSource?)e.NewValue)));
    public static readonly DependencyProperty ViewportRectProperty = DependencyProperty.Register(
        nameof(ViewportRect), typeof(Rect), typeof(ViewportThumbnail),
        new FrameworkPropertyMetadata(new Rect(0, 0, 1, 1), (d, _) => ((ViewportThumbnail)d).InvalidateVisual()));

    private static readonly Pen ViewportPen = CreateViewportPen();
    private WriteableBitmap? _liveBitmap;

    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public Rect ViewportRect
    {
        get => (Rect)GetValue(ViewportRectProperty);
        set => SetValue(ViewportRectProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var bounds = new Rect(RenderSize);
        drawingContext.DrawRectangle(Brushes.Black, null, bounds);
        var source = Source;
        if (source is null || RenderSize.Width <= 0 || RenderSize.Height <= 0) return;

        double imageWidth = source is BitmapSource bitmap ? bitmap.PixelWidth : source.Width;
        double imageHeight = source is BitmapSource bitmapSource ? bitmapSource.PixelHeight : source.Height;
        if (!double.IsFinite(imageWidth) || !double.IsFinite(imageHeight) || imageWidth <= 0 || imageHeight <= 0)
            return;

        double scale = Math.Min(RenderSize.Width / imageWidth, RenderSize.Height / imageHeight);
        double drawWidth = imageWidth * scale;
        double drawHeight = imageHeight * scale;
        var imageBounds = new Rect((RenderSize.Width - drawWidth) / 2, (RenderSize.Height - drawHeight) / 2,
            drawWidth, drawHeight);
        drawingContext.DrawImage(source, imageBounds);

        Rect viewport = ViewportRect;
        if (viewport.IsEmpty) viewport = new Rect(0, 0, 1, 1);
        double left = Math.Clamp(viewport.Left, 0, 1);
        double top = Math.Clamp(viewport.Top, 0, 1);
        double right = Math.Clamp(viewport.Right, left, 1);
        double bottom = Math.Clamp(viewport.Bottom, top, 1);
        var frame = new Rect(imageBounds.Left + left * imageBounds.Width,
            imageBounds.Top + top * imageBounds.Height,
            (right - left) * imageBounds.Width,
            (bottom - top) * imageBounds.Height);
        if (frame.Width > 0 && frame.Height > 0)
            drawingContext.DrawRectangle(null, ViewportPen, frame);
    }

    private void SetSource(ImageSource? source)
    {
        if (_liveBitmap is not null) _liveBitmap.Changed -= OnLiveBitmapChanged;
        _liveBitmap = source as WriteableBitmap;
        if (_liveBitmap is not null) _liveBitmap.Changed += OnLiveBitmapChanged;
        InvalidateVisual();
    }

    private void OnLiveBitmapChanged(object? sender, EventArgs e) => InvalidateVisual();

    private static Pen CreateViewportPen()
    {
        var brush = new SolidColorBrush(Color.FromRgb(255, 140, 0));
        brush.Freeze();
        var pen = new Pen(brush, 2);
        pen.Freeze();
        return pen;
    }
}
