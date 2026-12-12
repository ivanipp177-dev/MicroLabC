using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

using MicroLab.Measurement;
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
    public static readonly DependencyProperty MeasurementsProperty = DependencyProperty.Register(
        nameof(Measurements), typeof(ObservableCollection<IMeasurementFigure>), typeof(CameraView));
    public static readonly DependencyProperty ActiveMeasurementToolProperty = DependencyProperty.Register(
        nameof(ActiveMeasurementTool), typeof(MeasurementToolKind), typeof(CameraView),
        new PropertyMetadata(MeasurementToolKind.None));
    public static readonly DependencyProperty MicrometersPerPixelProperty = DependencyProperty.Register(
        nameof(MicrometersPerPixel), typeof(double), typeof(CameraView));
    public static readonly DependencyProperty SelectedMeasurementIdProperty = DependencyProperty.Register(
        nameof(SelectedMeasurementId), typeof(Guid?), typeof(CameraView));
    public static readonly DependencyProperty ScaleBarVisibleProperty = DependencyProperty.Register(
        nameof(ScaleBarVisible), typeof(bool), typeof(CameraView));
    public static readonly DependencyProperty ScaleBarSelectedProperty = DependencyProperty.Register(
        nameof(ScaleBarSelected), typeof(bool), typeof(CameraView));
    public static readonly DependencyProperty ScaleBarPositionProperty = DependencyProperty.Register(
        nameof(ScaleBarPosition), typeof(Point?), typeof(CameraView));
    public static readonly DependencyProperty SignificantDigitsProperty = DependencyProperty.Register(
        nameof(SignificantDigits), typeof(int), typeof(CameraView), new PropertyMetadata(2));
    public static readonly DependencyProperty MeasurementLineColorProperty = DependencyProperty.Register(
        nameof(MeasurementLineColor), typeof(Color), typeof(CameraView), new PropertyMetadata(Colors.Yellow));
    public static readonly DependencyProperty ScaleBarLengthMicrometersProperty = DependencyProperty.Register(
        nameof(ScaleBarLengthMicrometers), typeof(double), typeof(CameraView), new PropertyMetadata(10d));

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
        _zoomImage.SetBinding(ZoomImageView.MeasurementsProperty,
            new Binding(nameof(Measurements)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.ActiveMeasurementToolProperty,
            new Binding(nameof(ActiveMeasurementTool)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.MicrometersPerPixelProperty,
            new Binding(nameof(MicrometersPerPixel)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.SelectedMeasurementIdProperty,
            new Binding(nameof(SelectedMeasurementId)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.ScaleBarVisibleProperty,
            new Binding(nameof(ScaleBarVisible)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.ScaleBarSelectedProperty,
            new Binding(nameof(ScaleBarSelected)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.ScaleBarPositionProperty,
            new Binding(nameof(ScaleBarPosition)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.SignificantDigitsProperty,
            new Binding(nameof(SignificantDigits)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.MeasurementLineColorProperty,
            new Binding(nameof(MeasurementLineColor)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.ScaleBarLengthMicrometersProperty,
            new Binding(nameof(ScaleBarLengthMicrometers)) { Source = this });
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

    public ObservableCollection<IMeasurementFigure>? Measurements
    {
        get => (ObservableCollection<IMeasurementFigure>?)GetValue(MeasurementsProperty);
        set => SetValue(MeasurementsProperty, value);
    }

    public MeasurementToolKind ActiveMeasurementTool
    {
        get => (MeasurementToolKind)GetValue(ActiveMeasurementToolProperty);
        set => SetValue(ActiveMeasurementToolProperty, value);
    }

    public double MicrometersPerPixel
    {
        get => (double)GetValue(MicrometersPerPixelProperty);
        set => SetValue(MicrometersPerPixelProperty, value);
    }

    public Guid? SelectedMeasurementId
    {
        get => (Guid?)GetValue(SelectedMeasurementIdProperty);
        set => SetValue(SelectedMeasurementIdProperty, value);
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
