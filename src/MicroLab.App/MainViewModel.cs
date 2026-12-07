using System.IO;
using System.Collections.ObjectModel;
using System.Diagnostics;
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
    private bool _syncing;

    public MainViewModel(CaptureSession session)
    {
        _session = session;
        _session.CameraFaulted += OnCameraFaulted;
        Presenter = new FramePresenter();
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
    public ObservableCollection<CameraInfo> Cameras { get; } = [];
    public ObservableCollection<Resolution> Resolutions { get; } = [];
    public IReadOnlyList<CodecItem> Codecs { get; }

    [ObservableProperty] private CameraInfo? _selectedCamera;
    [ObservableProperty] private Resolution? _selectedResolution;
    [ObservableProperty] private CodecItem _selectedCodec;
    [ObservableProperty] private string _outputDirectory;
    [ObservableProperty] private string _fpsText = "0";
    [ObservableProperty] private string _status = "Камера не открыта";
    [ObservableProperty] private string _frameInfo = "";
    [ObservableProperty] private string? _warning;
    [ObservableProperty] private string _recordInfo = "";

    [ObservableProperty] private bool _autoExposure;
    [ObservableProperty] private double _exposureMs;
    [ObservableProperty] private double _exposureMinMs;
    [ObservableProperty] private double _exposureMaxMs = 1000;
    [ObservableProperty] private double _gain = 100;
    [ObservableProperty] private double _gainMin = 100;
    [ObservableProperty] private double _gainMax = 100;
    [ObservableProperty] private bool _gainSupported;
    [ObservableProperty] private bool _whiteBalanceSupported;

    public bool IsOpen => _session.Camera is not null;
    public bool IsRecording => _session.IsRecording;
    public bool CanChangeResolution => IsOpen && !IsRecording;
    public string RecordButtonText => IsRecording ? "Остановить запись" : "Начать запись";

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
        WhiteBalanceCommand.NotifyCanExecuteChanged();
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

    partial void OnSelectedCameraChanged(CameraInfo? value) => OpenCommand.NotifyCanExecuteChanged();

    private bool CanOpen() => SelectedCamera is not null && !IsRecording;

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private void Open()
    {
        Presenter.Attach(null);
        var cam = _session.Open(SelectedCamera!);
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
            AutoExposure = c.AutoExposure;
            GainSupported = c.GainRange is not null;
            if (c.GainRange is { } g) { GainMin = g.Min; GainMax = g.Max; Gain = c.Gain; }
            WhiteBalanceSupported = c.SupportsWhiteBalance;
        }
        finally { _syncing = false; }
        WhiteBalanceCommand.NotifyCanExecuteChanged();
    }

    partial void OnAutoExposureChanged(bool value)
    {
        if (_syncing || _session.Camera?.Controls is not { } c) return;
        c.AutoExposure = value;
    }

    partial void OnExposureMsChanged(double value)
    {
        if (_syncing || AutoExposure || _session.Camera?.Controls is not { } c) return;
        c.ExposureTimeUs = (uint)Math.Max(1, value * 1000);
    }

    partial void OnGainChanged(double value)
    {
        if (_syncing || _session.Camera?.Controls is not { } c || !GainSupported) return;
        c.Gain = (ushort)Math.Round(value);
    }

    private bool CanWhiteBalance() => IsOpen && WhiteBalanceSupported;

    [RelayCommand(CanExecute = nameof(CanWhiteBalance))]
    private void WhiteBalance() => _session.Camera?.Controls?.WhiteBalanceOnce();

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
    private void Snapshot()
    {
        ApplySettings();
        var path = _session.Snapshot();
        Status = "Снимок: " + path;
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
