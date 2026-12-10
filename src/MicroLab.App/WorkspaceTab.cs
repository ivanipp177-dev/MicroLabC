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

    public string Header { get; } = header;
    public bool CanClose { get; } = canClose;
    public ObservableCollection<LineMeasurement> LineMeasurements { get; } = [];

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
