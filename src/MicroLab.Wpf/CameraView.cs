using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace MicroLab.Wpf;

/// <summary>Элемент для показа видео с масштабированием колесом мыши.</summary>
public sealed class CameraView : Border
{
    public static readonly DependencyProperty PresenterProperty = DependencyProperty.Register(
        nameof(Presenter), typeof(FramePresenter), typeof(CameraView),
        new PropertyMetadata(null, (d, e) => ((CameraView)d).Bind((FramePresenter?)e.NewValue)));
    public static readonly DependencyProperty ViewportRectProperty = DependencyProperty.Register(
        nameof(ViewportRect), typeof(Rect), typeof(CameraView),
        new FrameworkPropertyMetadata(new Rect(0, 0, 1, 1)));
    public static readonly DependencyProperty LineMeasurementsProperty = DependencyProperty.Register(
        nameof(LineMeasurements), typeof(ObservableCollection<LineMeasurement>), typeof(CameraView));
    public static readonly DependencyProperty IsLineMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsLineMeasurementMode), typeof(bool), typeof(CameraView));
    public static readonly DependencyProperty MicrometersPerPixelProperty = DependencyProperty.Register(
        nameof(MicrometersPerPixel), typeof(double), typeof(CameraView));

    private readonly ZoomImageView _zoomImage = new()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch,
    };
    private readonly TextBlock _placeholder = new()
    {
        Text = "Нет изображения",
        Foreground = Brushes.Gray,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false,
    };

    public CameraView()
    {
        Background = new SolidColorBrush(Color.FromRgb(17, 17, 17));
        var grid = new Grid();
        grid.Children.Add(_zoomImage);
        grid.Children.Add(_placeholder);
        Child = grid;
        _zoomImage.SetBinding(ZoomImageView.ViewportRectProperty,
            new Binding(nameof(ViewportRect)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.LineMeasurementsProperty,
            new Binding(nameof(LineMeasurements)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.IsLineMeasurementModeProperty,
            new Binding(nameof(IsLineMeasurementMode)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.MicrometersPerPixelProperty,
            new Binding(nameof(MicrometersPerPixel)) { Source = this });
    }

    public FramePresenter? Presenter
    {
        get => (FramePresenter?)GetValue(PresenterProperty);
        set => SetValue(PresenterProperty, value);
    }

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

    public string PlaceholderText
    {
        get => _placeholder.Text;
        set => _placeholder.Text = value;
    }

    private void Bind(FramePresenter? p)
    {
        if (p is null)
        {
            BindingOperations.ClearBinding(_zoomImage, ZoomImageView.SourceProperty);
            BindingOperations.ClearBinding(_placeholder, VisibilityProperty);
            return;
        }

        _zoomImage.SetBinding(ZoomImageView.SourceProperty,
            new Binding(nameof(FramePresenter.Source)) { Source = p });
        _placeholder.SetBinding(VisibilityProperty, new Binding(nameof(FramePresenter.Source))
        {
            Source = p,
            Converter = NullToVisible.Instance,
        });
    }

    private sealed class NullToVisible : IValueConverter
    {
        public static readonly NullToVisible Instance = new();
        public object Convert(object? value, Type t, object? p, System.Globalization.CultureInfo c) =>
            value is null ? Visibility.Visible : Visibility.Collapsed;
        public object ConvertBack(object? value, Type t, object? p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
    }
}
