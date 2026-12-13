using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MicroLab.Core;
using MicroLab.Imaging;
using WpfPixelFormats = System.Windows.Media.PixelFormats;

namespace MicroLab.Wpf;

/// <summary>
/// Показывает кадры камеры в WPF. Подписывается на <see cref="ICamera.FrameArrived"/>
/// (поток камеры) и перерисовывает <see cref="Source"/> в UI-потоке не чаще, чем успевает UI.
/// </summary>
public sealed class FramePresenter : INotifyPropertyChanged, IDisposable
{
    private readonly Dispatcher _dispatcher;
    private ICamera? _camera;
    private WriteableBitmap? _bitmap;
    private ColorAdjustment _colorAdjustment = ColorAdjustment.Neutral;
    private long _lastColorRenderTick;
    private int _pending;

    public FramePresenter(Dispatcher? dispatcher = null)
    {
        _dispatcher = dispatcher ?? Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
    }

    /// <summary>Источник изображения для <c>Image.Source</c>.</summary>
    public ImageSource? Source => _bitmap;

    /// <summary>Номер последнего показанного кадра.</summary>
    public long ShownSequence { get; private set; } = -1;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Устанавливает цветокоррекцию только для отображаемого предпросмотра.</summary>
    public void SetColorAdjustment(ColorAdjustment adjustment)
    {
        if (_colorAdjustment == adjustment) return;
        _colorAdjustment = adjustment;
        if (_camera is not null) Render();
    }

    public void Attach(ICamera? camera)
    {
        if (_camera is not null) _camera.FrameArrived -= OnFrame;
        _camera = camera;
        if (_camera is not null) _camera.FrameArrived += OnFrame;
        else Clear();
    }

    public void Clear()
    {
        _bitmap = null;
        ShownSequence = -1;
        OnPropertyChanged(nameof(Source));
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        // если предыдущая отрисовка ещё не выполнена — не ставим новую в очередь
        if (Interlocked.Exchange(ref _pending, 1) == 1) return;
        _dispatcher.BeginInvoke(DispatcherPriority.Render, Render);
    }

    private void Render()
    {
        Interlocked.Exchange(ref _pending, 0);
        using var lease = _camera?.AcquireLatestFrame();
        if (lease is null) return;
        var f = lease.Frame;
        if (!_colorAdjustment.IsNeutral)
        {
            long pixelCount = (long)f.Width * f.Height;
            long intervalMs = pixelCount switch
            {
                <= 2_000_000 => 60,
                <= 4_000_000 => 120,
                _ => 250,
            };
            long now = Environment.TickCount64;
            if (now - _lastColorRenderTick < intervalMs) return;
            _lastColorRenderTick = now;
        }
        var fmt = f.Format switch
        {
            Core.PixelFormat.Bgr32 => WpfPixelFormats.Bgr32,
            Core.PixelFormat.Bgr24 => WpfPixelFormats.Bgr24,
            Core.PixelFormat.Gray8 => WpfPixelFormats.Gray8,
            _ => WpfPixelFormats.Bgr32,
        };
        bool recreate = _bitmap is null || _bitmap.PixelWidth != f.Width || _bitmap.PixelHeight != f.Height || _bitmap.Format != fmt;
        if (recreate) _bitmap = new WriteableBitmap(f.Width, f.Height, 96, 96, fmt, null);
        if (_colorAdjustment.IsNeutral)
        {
            _bitmap!.WritePixels(new Int32Rect(0, 0, f.Width, f.Height), f.Data, f.Stride, 0);
        }
        else
        {
            int dataLength = checked(f.Stride * f.Height);
            using var adjustedData = FrameBufferPool.Shared.Rent(dataLength);
            ColorAdjustmentProcessor.Transform(f.Data, adjustedData.Buffer, f.Width, f.Height, f.Stride,
                f.Format, _colorAdjustment);
            _bitmap!.WritePixels(new Int32Rect(0, 0, f.Width, f.Height), adjustedData.Buffer, f.Stride, 0);
        }
        ShownSequence = f.Sequence;
        if (recreate) OnPropertyChanged(nameof(Source));
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose() => Attach(null);
}
