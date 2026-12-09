using System.IO;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicroLab.Capture;
using MicroLab.Core;
using MicroLab.Recording;
using MicroLab.Wpf;

namespace MicroLab.App;

public sealed record CodecItem(VideoCodec Codec, string Name)
{
    public override string ToString() => Name;
}

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly CaptureSession _session;
    private readonly DispatcherTimer _timer;
    private const double ExposureSliderCurve = 1.7;
    private bool _syncing;

    public MainViewModel(CaptureSession session)
    {
        _session = session;
        _session.CameraFaulted += OnCameraFaulted;
        Presenter = new FramePresenter();
        WorkspaceTabs = [new LivePreviewTab()];
        _selectedWorkspaceTab = WorkspaceTabs[0];
        Codecs = [.. Enum.GetValues<VideoCodec>().Select(c => new CodecItem(c, c.DisplayName()))];
        _selectedCodec = Codecs.First(c => c.Codec == session.Settings.Codec);
        _outputDirectory = session.Settings.OutputDirectory;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => Tick(), Dispatcher.CurrentDispatcher);
        _timer.Start();
        if (!Ffmpeg.IsAvailable)
            Warning = "ffmpeg не найден: запись видео недоступна. Установите: winget install Gyan.FFmpeg";
        RefreshCameras();
    }

    public FramePresenter Presenter { get; }
    public ObservableCollection<WorkspaceTab> WorkspaceTabs { get; } = [];
    public ObservableCollection<CameraInfo> Cameras { get; } = [];
    public ObservableCollection<Resolution> Resolutions { get; } = [];
    public IReadOnlyList<CodecItem> Codecs { get; }

    [ObservableProperty] private CameraInfo? _selectedCamera;
    [ObservableProperty] private Resolution? _selectedResolution;
    [ObservableProperty] private WorkspaceTab? _selectedWorkspaceTab;
    [ObservableProperty] private CodecItem _selectedCodec;
    [ObservableProperty] private string _outputDirectory;
    [ObservableProperty] private string _fpsText = "0";
    [ObservableProperty] private string _status = "Камера не открыта";
    [ObservableProperty] private string _frameInfo = "";
    [ObservableProperty] private string? _warning;
    [ObservableProperty] private string _recordInfo = "";

    [ObservableProperty] private bool _autoExposure;
    [ObservableProperty] private double _exposureMs;
    [ObservableProperty] private double _exposureSliderValue;
    [ObservableProperty] private double _exposureMinMs;
    [ObservableProperty] private double _exposureMaxMs = 1000;
    [ObservableProperty] private double _gain = 100;
    [ObservableProperty] private double _gainMin = 100;
    [ObservableProperty] private double _gainMax = 100;
    [ObservableProperty] private bool _gainSupported;
    [ObservableProperty] private bool _whiteBalanceSupported;
    [ObservableProperty] private bool _whiteBalanceChecked;

    public bool IsOpen => _session.Camera is not null;
    public bool IsRecording => _session.IsRecording;
    public bool CanChangeResolution => IsOpen && !IsRecording;
    public string RecordButtonText => IsRecording ? "Остановить запись" : "Начать запись";
    public string ExposureDisplayText => FormatExposure(ExposureMs);
    public bool IsSnapshotSelected => SelectedWorkspaceTab is SnapshotTab;
    public string SelectedImageInfo => SelectedWorkspaceTab is SnapshotTab snapshot
        ? $"{Path.GetFileName(snapshot.Path)}    {snapshot.Image.PixelWidth} × {snapshot.Image.PixelHeight} px    {snapshot.ZoomFactor:P1}"
        : "";

    private void NotifyState()
    {
        OnPropertyChanged(nameof(IsOpen));
        OnPropertyChanged(nameof(IsRecording));
        OnPropertyChanged(nameof(CanChangeResolution));
        OnPropertyChanged(nameof(RecordButtonText));
        OpenCommand.NotifyCanExecuteChanged();
        CloseCommand.NotifyCanExecuteChanged();
        ToggleRecordCommand.NotifyCanExecuteChanged();
        SnapshotCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void RefreshCameras()
    {
        Cameras.Clear();
        try
        {
            foreach (var c in _session.FindCameras()) Cameras.Add(c);
        }
        catch (Exception ex)
        {
            Warning = "Ошибка поиска камер: " + ex.Message;
        }
        SelectedCamera ??= Cameras.FirstOrDefault();
        if (Cameras.Count == 0) Status = "Камеры не найдены. Проверьте подключение и драйвер ToupTek (или запустите с --sim).";
        OpenCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedCameraChanged(CameraInfo? value)
    {
        OpenCommand.NotifyCanExecuteChanged();
        if (value is not null && !IsRecording)
            OpenCommand.Execute(null);
    }

    partial void OnSelectedWorkspaceTabChanged(WorkspaceTab? value)
    {
        OnPropertyChanged(nameof(IsSnapshotSelected));
        OnPropertyChanged(nameof(SelectedImageInfo));
    }

    private bool CanOpen() => SelectedCamera is not null && !IsRecording;

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private void Open()
    {
        if (SelectedCamera is not { } selected) return;

        Presenter.Attach(null);
        try
        {
            var cam = _session.Open(selected);
            Presenter.Attach(cam);
            _syncing = true;
            Resolutions.Clear();
            foreach (var r in _session.Resolutions) Resolutions.Add(r);
            SelectedResolution = cam.CurrentResolution;
            _syncing = false;
            Warning = _session.MinResolutionSupported
                ? (Ffmpeg.IsAvailable ? null : Warning)
                : $"Камера не поддерживает {_session.Settings.MinWidth}x{_session.Settings.MinHeight}; показаны все разрешения.";
            cam.ExposureChanged += (_, _) => App.Current.Dispatcher.BeginInvoke(LoadControls);
            LoadControls();
            Status = $"Открыта: {cam.Info.Name}";
        }
        catch (Exception ex)
        {
            _syncing = false;
            Presenter.Attach(null);
            _session.Close();
            Resolutions.Clear();
            SelectedResolution = null;
            Status = $"Не удалось открыть камеру «{selected.Name}»";
            Warning = "Ошибка подключения к камере: " + ex.Message;
        }
        NotifyState();
    }

    private bool CanClose() => IsOpen;

    [RelayCommand(CanExecute = nameof(CanClose))]
    private void Close()
    {
        Presenter.Attach(null);
        _session.Close();
        Resolutions.Clear();
        Status = "Камера закрыта";
        FrameInfo = "";
        RecordInfo = "";
        NotifyState();
    }

    partial void OnSelectedResolutionChanged(Resolution? value)
    {
        if (_syncing || value is null || !IsOpen || value == _session.Camera!.CurrentResolution) return;
        _session.ChangeResolution(value.Value);
    }

    private void LoadControls()
    {
        var c = _session.Camera?.Controls;
        if (c is null) return;
        _syncing = true;
        try
        {
            var (min, max) = c.ExposureTimeRange;
            ExposureMinMs = min / 1000.0;
            ExposureMaxMs = Math.Min(max / 1000.0, 2000);
            ExposureMs = c.ExposureTimeUs / 1000.0;
            ExposureSliderValue = ExposureToSlider(ExposureMs, ExposureMinMs, ExposureMaxMs);
            AutoExposure = c.AutoExposure;
            GainSupported = c.GainRange is not null;
            if (c.GainRange is { } g) { GainMin = g.Min; GainMax = g.Max; Gain = c.Gain; }
            WhiteBalanceSupported = c.SupportsWhiteBalance;
            WhiteBalanceChecked = false;
        }
        finally { _syncing = false; }
    }

    partial void OnAutoExposureChanged(bool value)
    {
        if (_syncing || _session.Camera?.Controls is not { } c) return;
        c.AutoExposure = value;
    }

    partial void OnExposureSliderValueChanged(double value)
    {
        if (_syncing) return;
        ExposureMs = SliderToExposure(value, ExposureMinMs, ExposureMaxMs);
    }

    partial void OnExposureMsChanged(double value)
    {
        OnPropertyChanged(nameof(ExposureDisplayText));
        if (_syncing || AutoExposure || _session.Camera?.Controls is not { } c) return;
        c.ExposureTimeUs = (uint)Math.Max(1, value * 1000);
    }

    private static double SliderToExposure(double sliderValue, double minMs, double maxMs)
    {
        minMs = Math.Max(minMs, 0.001);
        if (maxMs <= minMs) return minMs;
        double position = Math.Clamp(sliderValue / 100.0, 0, 1);
        double logPosition = Math.Pow(position, ExposureSliderCurve);
        return minMs * Math.Pow(maxMs / minMs, logPosition);
    }

    private static double ExposureToSlider(double exposureMs, double minMs, double maxMs)
    {
        minMs = Math.Max(minMs, 0.001);
        if (maxMs <= minMs) return 0;
        double logPosition = Math.Log(Math.Clamp(exposureMs, minMs, maxMs) / minMs)
            / Math.Log(maxMs / minMs);
        return 100.0 * Math.Pow(Math.Clamp(logPosition, 0, 1), 1.0 / ExposureSliderCurve);
    }

    private static string FormatExposure(double milliseconds)
    {
        if (milliseconds >= 20)
            return (Math.Round(milliseconds / 10.0, MidpointRounding.AwayFromZero) * 10)
                .ToString("0", System.Globalization.CultureInfo.CurrentCulture);
        if (milliseconds >= 1)
            return Math.Round(milliseconds, MidpointRounding.AwayFromZero)
                .ToString("0", System.Globalization.CultureInfo.CurrentCulture);
        return milliseconds.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
    }

    partial void OnWhiteBalanceCheckedChanged(bool value)
    {
        if (!_syncing && value && _session.Camera?.Controls is { SupportsWhiteBalance: true } controls)
            controls.WhiteBalanceOnce();
    }

    partial void OnGainChanged(double value)
    {
        if (_syncing || _session.Camera?.Controls is not { } c || !GainSupported) return;
        c.Gain = (ushort)Math.Round(value);
    }

    private bool CanRecord() => IsOpen && (IsRecording || Ffmpeg.IsAvailable);

    [RelayCommand(CanExecute = nameof(CanRecord))]
    private void ToggleRecord()
    {
        if (IsRecording)
        {
            var r = _session.StopRecording();
            RecordInfo = $"Сохранено: {Path.GetFileName(r.Path)} ({r.Duration:mm\\:ss}, кадров {r.Frames}, повторов {r.RepeatedFrames})";
            Status = "Запись сохранена: " + r.Path;
        }
        else
        {
            ApplySettings();
            var rec = _session.StartRecording();
            Status = $"Запись: {rec.Options.Path}  ({rec.Options.Width}x{rec.Options.Height}, {rec.Options.Fps:0.##} к/с)";
        }
        NotifyState();
    }

    private bool CanSnapshot() => IsOpen;

    [RelayCommand(CanExecute = nameof(CanSnapshot))]
    private void Snapshot() => SaveCurrentFrame();

    public void OpenImage(string path)
    {
        var image = LoadImage(path);
        var tab = new SnapshotTab(path, image);
        tab.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SnapshotTab.ZoomFactor) && ReferenceEquals(SelectedWorkspaceTab, tab))
                OnPropertyChanged(nameof(SelectedImageInfo));
        };
        WorkspaceTabs.Add(tab);
        SelectedWorkspaceTab = tab;
        Status = "Открыто: " + Path.GetFileName(path);
    }

    public string SaveSelected(string? targetPath = null)
    {
        if (SelectedWorkspaceTab is SnapshotTab snapshot)
            return SaveSnapshot(snapshot, targetPath);
        if (SelectedWorkspaceTab is LivePreviewTab)
            return SaveCurrentFrame(targetPath);
        throw new InvalidOperationException("Нет активной вкладки для сохранения.");
    }

    private string SaveCurrentFrame(string? targetPath = null)
    {
        ApplySettings();
        string path;
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            path = _session.Snapshot();
        }
        else
        {
            var frame = _session.Camera?.LatestFrame ?? throw new InvalidOperationException("Нет кадра для сохранения.");
            path = Path.GetFullPath(targetPath);
            PngWriter.Save(frame, path);
        }

        OpenImage(path);
        Status = "Снимок сохранён: " + Path.GetFileName(path);
        return path;
    }

    private string SaveSnapshot(SnapshotTab snapshot, string? targetPath)
    {
        string path = Path.GetFullPath(targetPath ?? snapshot.Path);
        SaveBitmap(snapshot.Image, path);
        if (!string.Equals(Path.GetFullPath(snapshot.Path), path, StringComparison.OrdinalIgnoreCase))
            OpenImage(path);
        else
            Status = "Снимок сохранён: " + Path.GetFileName(path);
        return path;
    }

    private static BitmapImage LoadImage(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(Path.GetFullPath(path));
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static void SaveBitmap(BitmapSource image, string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        BitmapEncoder encoder = extension switch
        {
            ".jpg" or ".jpeg" => new JpegBitmapEncoder(),
            ".bmp" => new BmpBitmapEncoder(),
            ".tif" or ".tiff" => new TiffBitmapEncoder(),
            _ => new PngBitmapEncoder(),
        };
        encoder.Frames.Add(BitmapFrame.Create(image));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        encoder.Save(stream);
    }

    [RelayCommand]
    private void CloseSnapshotTab(WorkspaceTab? tab)
    {
        if (tab is not SnapshotTab || !WorkspaceTabs.Contains(tab)) return;
        int index = WorkspaceTabs.IndexOf(tab);
        WorkspaceTabs.Remove(tab);
        if (ReferenceEquals(SelectedWorkspaceTab, tab))
            SelectedWorkspaceTab = WorkspaceTabs[Math.Clamp(index - 1, 0, WorkspaceTabs.Count - 1)];
    }

    [RelayCommand]
    private void OpenFolder()
    {
        Directory.CreateDirectory(OutputDirectory);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{OutputDirectory}\"") { UseShellExecute = true });
    }

    public void SetOutputDirectory(string dir) => OutputDirectory = dir;

    private void ApplySettings()
    {
        var s = _session.Settings;
        s.Codec = SelectedCodec.Codec;
        s.OutputDirectory = OutputDirectory;
        s.RecordFps = double.TryParse(FpsText.Replace(',', '.'), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var f) && f > 0 ? f : 0;
    }

    private void Tick()
    {
        var cam = _session.Camera;
        if (cam is null) return;
        var r = cam.CurrentResolution;
        FrameInfo = $"{r?.Width}x{r?.Height}   {cam.MeasuredFps:0.0} к/с   кадров: {cam.TotalFrames}";
        if (_session.Recorder is { } rec)
        {
            RecordInfo = rec.Error is { } err
                ? "Ошибка записи: " + err
                : $"REC {rec.Duration:hh\\:mm\\:ss}   кадров {rec.Frames}, повторов {rec.RepeatedFrames}";
        }
    }

    private void OnCameraFaulted(object? sender, CameraFault fault)
    {
        App.Current.Dispatcher.BeginInvoke(() =>
        {
            if (fault.Kind == CameraFaultKind.NoFrameTimeout)
            {
                Status = "Нет кадров от камеры: " + fault.Message;
                return;
            }
            Close();
            Warning = "Сбой камеры: " + fault.Message + ". Запись остановлена.";
            RefreshCameras();
        });
    }

    public void Dispose()
    {
        _timer.Stop();
        Presenter.Dispose();
        _session.Dispose();
    }
}
