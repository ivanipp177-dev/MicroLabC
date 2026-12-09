using System.ComponentModel;
using System.Windows.Media.Imaging;

namespace MicroLab.App;

public abstract class WorkspaceTab(string header, bool canClose)
{
    public string Header { get; } = header;
    public bool CanClose { get; } = canClose;
}

public sealed class LivePreviewTab() : WorkspaceTab("Камера", canClose: false);

public sealed class SnapshotTab(string path, BitmapImage image) : WorkspaceTab(System.IO.Path.GetFileName(path), canClose: true), INotifyPropertyChanged
{
    private double _zoomFactor = 1;

    public string Path { get; } = path;
    public BitmapImage Image { get; } = image;
    public double ZoomFactor
    {
        get => _zoomFactor;
        set
        {
            if (Math.Abs(_zoomFactor - value) < 0.0001) return;
            _zoomFactor = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ZoomFactor)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
