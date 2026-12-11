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
    public static readonly DependencyProperty SelectedLineIdProperty = DependencyProperty.Register(
        nameof(SelectedLineId), typeof(Guid?), typeof(CameraView));
    public static readonly DependencyProperty CircleMeasurementsProperty = DependencyProperty.Register(
        nameof(CircleMeasurements), typeof(ObservableCollection<CircleMeasurement>), typeof(CameraView));
    public static readonly DependencyProperty IsCircleMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsCircleMeasurementMode), typeof(bool), typeof(CameraView));
    public static readonly DependencyProperty SelectedCircleIdProperty = DependencyProperty.Register(
        nameof(SelectedCircleId), typeof(Guid?), typeof(CameraView));
    public static readonly DependencyProperty EllipseMeasurementsProperty = DependencyProperty.Register(
        nameof(EllipseMeasurements), typeof(ObservableCollection<EllipseMeasurement>), typeof(CameraView));
    public static readonly DependencyProperty IsEllipseMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsEllipseMeasurementMode), typeof(bool), typeof(CameraView));
    public static readonly DependencyProperty SelectedEllipseIdProperty = DependencyProperty.Register(
        nameof(SelectedEllipseId), typeof(Guid?), typeof(CameraView));
    public static readonly DependencyProperty FreeContourMeasurementsProperty = DependencyProperty.Register(
        nameof(FreeContourMeasurements), typeof(ObservableCollection<FreeContourMeasurement>), typeof(CameraView));
    public static readonly DependencyProperty IsFreeContourMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsFreeContourMeasurementMode), typeof(bool), typeof(CameraView));
    public static readonly DependencyProperty SelectedFreeContourIdProperty = DependencyProperty.Register(
        nameof(SelectedFreeContourId), typeof(Guid?), typeof(CameraView));
    public static readonly DependencyProperty RectangleMeasurementsProperty = DependencyProperty.Register(
        nameof(RectangleMeasurements), typeof(ObservableCollection<RectangleMeasurement>), typeof(CameraView));
    public static readonly DependencyProperty IsRectangleMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsRectangleMeasurementMode), typeof(bool), typeof(CameraView));
    public static readonly DependencyProperty SelectedRectangleIdProperty = DependencyProperty.Register(
        nameof(SelectedRectangleId), typeof(Guid?), typeof(CameraView));
    public static readonly DependencyProperty PolylineMeasurementsProperty = DependencyProperty.Register(
        nameof(PolylineMeasurements), typeof(ObservableCollection<PolylineMeasurement>), typeof(CameraView));
    public static readonly DependencyProperty IsPolylineMeasurementModeProperty = DependencyProperty.Register(
        nameof(IsPolylineMeasurementMode), typeof(bool), typeof(CameraView));
    public static readonly DependencyProperty SelectedPolylineIdProperty = DependencyProperty.Register(
        nameof(SelectedPolylineId), typeof(Guid?), typeof(CameraView));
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
        _zoomImage.SetBinding(ZoomImageView.LineMeasurementsProperty,
            new Binding(nameof(LineMeasurements)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.IsLineMeasurementModeProperty,
            new Binding(nameof(IsLineMeasurementMode)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.MicrometersPerPixelProperty,
            new Binding(nameof(MicrometersPerPixel)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.SelectedLineIdProperty,
            new Binding(nameof(SelectedLineId)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.CircleMeasurementsProperty,
            new Binding(nameof(CircleMeasurements)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.IsCircleMeasurementModeProperty,
            new Binding(nameof(IsCircleMeasurementMode)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.SelectedCircleIdProperty,
            new Binding(nameof(SelectedCircleId)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.EllipseMeasurementsProperty,
            new Binding(nameof(EllipseMeasurements)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.IsEllipseMeasurementModeProperty,
            new Binding(nameof(IsEllipseMeasurementMode)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.SelectedEllipseIdProperty,
            new Binding(nameof(SelectedEllipseId)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.FreeContourMeasurementsProperty,
            new Binding(nameof(FreeContourMeasurements)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.IsFreeContourMeasurementModeProperty,
            new Binding(nameof(IsFreeContourMeasurementMode)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.SelectedFreeContourIdProperty,
            new Binding(nameof(SelectedFreeContourId)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.RectangleMeasurementsProperty,
            new Binding(nameof(RectangleMeasurements)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.IsRectangleMeasurementModeProperty,
            new Binding(nameof(IsRectangleMeasurementMode)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.SelectedRectangleIdProperty,
            new Binding(nameof(SelectedRectangleId)) { Source = this, Mode = BindingMode.TwoWay });
        _zoomImage.SetBinding(ZoomImageView.PolylineMeasurementsProperty,
            new Binding(nameof(PolylineMeasurements)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.IsPolylineMeasurementModeProperty,
            new Binding(nameof(IsPolylineMeasurementMode)) { Source = this });
        _zoomImage.SetBinding(ZoomImageView.SelectedPolylineIdProperty,
            new Binding(nameof(SelectedPolylineId)) { Source = this, Mode = BindingMode.TwoWay });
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
