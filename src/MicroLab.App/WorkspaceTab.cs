using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using MicroLab.Wpf;
using System.Windows.Media.Imaging;

namespace MicroLab.App;

public abstract class WorkspaceTab(string header, bool canClose) : INotifyPropertyChanged
{
    private Rect _viewportRect = new(0, 0, 1, 1);
    private Guid? _selectedLineId;
    private Guid? _selectedCircleId;
    private Guid? _selectedEllipseId;
    private Guid? _selectedFreeContourId;
    private Guid? _selectedRectangleId;
    private Guid? _selectedPolylineId;
    private bool _scaleBarVisible;
    private bool _scaleBarSelected;
    private Point? _scaleBarPosition;

    public string Header { get; } = header;
    public bool CanClose { get; } = canClose;
    public ObservableCollection<LineMeasurement> LineMeasurements { get; } = [];
    public ObservableCollection<CircleMeasurement> CircleMeasurements { get; } = [];
    public ObservableCollection<EllipseMeasurement> EllipseMeasurements { get; } = [];
    public ObservableCollection<FreeContourMeasurement> FreeContourMeasurements { get; } = [];
    public ObservableCollection<RectangleMeasurement> RectangleMeasurements { get; } = [];
    public ObservableCollection<PolylineMeasurement> PolylineMeasurements { get; } = [];

    public Guid? SelectedRectangleId
    {
        get => _selectedRectangleId;
        set
        {
            if (_selectedRectangleId == value) return;
            _selectedRectangleId = value;
            OnPropertyChanged();
        }
    }

    public Guid? SelectedPolylineId
    {
        get => _selectedPolylineId;
        set
        {
            if (_selectedPolylineId == value) return;
            _selectedPolylineId = value;
            OnPropertyChanged();
        }
    }

    public bool ScaleBarVisible
    {
        get => _scaleBarVisible;
        set
        {
            if (_scaleBarVisible == value) return;
            _scaleBarVisible = value;
            if (!value) ScaleBarSelected = false;
            OnPropertyChanged();
        }
    }

    public bool ScaleBarSelected
    {
        get => _scaleBarSelected;
        set
        {
            if (_scaleBarSelected == value) return;
            _scaleBarSelected = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Положение начала масштабной линейки в нормализованных координатах области просмотра.</summary>
    public Point? ScaleBarPosition
    {
        get => _scaleBarPosition;
        set
        {
            if (_scaleBarPosition == value) return;
            _scaleBarPosition = value;
            OnPropertyChanged();
        }
    }

    public Guid? SelectedFreeContourId
    {
        get => _selectedFreeContourId;
        set
        {
            if (_selectedFreeContourId == value) return;
            _selectedFreeContourId = value;
            OnPropertyChanged();
        }
    }

    public Guid? SelectedEllipseId
    {
        get => _selectedEllipseId;
        set
        {
            if (_selectedEllipseId == value) return;
            _selectedEllipseId = value;
            OnPropertyChanged();
        }
    }

    public Guid? SelectedCircleId
    {
        get => _selectedCircleId;
        set
        {
            if (_selectedCircleId == value) return;
            _selectedCircleId = value;
            OnPropertyChanged();
        }
    }

    public Guid? SelectedLineId
    {
        get => _selectedLineId;
        set
        {
            if (_selectedLineId == value) return;
            _selectedLineId = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Нормализованная область изображения, видимая в главном окне.</summary>
    public Rect ViewportRect
    {
        get => _viewportRect;
        set
        {
            if (_viewportRect == value) return;
            _viewportRect = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class LivePreviewTab() : WorkspaceTab("Камера", canClose: false);

public sealed class SnapshotTab(string path, BitmapImage image) : WorkspaceTab(System.IO.Path.GetFileName(path), canClose: true)
{
    private double _zoomFactor = 1;
    private BitmapSource _displayImage = image;

    public string Path { get; } = path;
    public BitmapImage Image { get; } = image;
    public BitmapSource DisplayImage
    {
        get => _displayImage;
        set
        {
            if (ReferenceEquals(_displayImage, value)) return;
            _displayImage = value;
            OnPropertyChanged();
        }
    }
    public double ZoomFactor
    {
        get => _zoomFactor;
        set
        {
            if (Math.Abs(_zoomFactor - value) < 0.0001) return;
            _zoomFactor = value;
            OnPropertyChanged();
        }
    }
}
