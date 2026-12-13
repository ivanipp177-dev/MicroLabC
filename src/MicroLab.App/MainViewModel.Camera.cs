using System.IO;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicroLab.Capture;
using MicroLab.Calibration;
using MicroLab.Core;
using MicroLab.Imaging;
using MicroLab.Recording;
using MicroLab.Wpf;
using Microsoft.Extensions.Logging;

using MicroLab.Measurement;
using CalibrationRecordModel = MicroLab.Calibration.CalibrationRecord;

namespace MicroLab.App;

public sealed partial class MainViewModel
{
    private bool CanOpen() => SelectedCamera is not null && !IsRecording;

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private void Open()
    {
        if (SelectedCamera is not { } selected) return;

        Presenter.Attach(null);
        try
        {
            var cam = _session.Open(selected);
            _logger?.LogInformation("Opened camera {CameraName} ({CameraId})", cam.Info.Name, cam.Info.Id);
            RecordSessionEvent("camera", $"Открыта камера {cam.Info.Name}.");
            if (cam.Controls is { } controls)
                controls.AutoExposure = _preferences.AutoExposureOnStartup;
            Presenter.Attach(cam);
            _syncing = true;
            Resolutions.Clear();
            foreach (var r in cam.Info.Resolutions.Distinct().OrderBy(r => r.Area).ThenBy(r => r.Width))
                Resolutions.Add(r);
            SelectedResolution = cam.CurrentResolution;
            _session.Settings.VideoResolution = cam.CurrentResolution;
            _syncing = false;
            Warning = _session.MinResolutionSupported
                ? (Ffmpeg.IsAvailable ? null : Warning)
                : $"Камера не поддерживает {_session.Settings.MinWidth}x{_session.Settings.MinHeight}; показаны все разрешения.";
            cam.ExposureChanged += OnExposureChanged;
            LoadControls();
            Status = $"Открыта: {cam.Info.Name}";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to open camera {CameraName}", selected.Name);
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
        RecordSessionEvent("camera", "Камера закрыта оператором.");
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
        _session.Settings.VideoResolution = value;
        _preferences.VideoResolution = value;
        _preferences.Save();
        NotifyCalibrationState();
    }

    private void OnExposureChanged(object? sender, EventArgs e) =>
        App.Current.Dispatcher.BeginInvoke(LoadControls);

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

    partial void OnToneChanged(double value)
    {
        OnPropertyChanged(nameof(ToneLabel));
        ApplyColorAdjustment();
    }

    partial void OnSaturationChanged(double value)
    {
        OnPropertyChanged(nameof(SaturationLabel));
        ApplyColorAdjustment();
    }

    partial void OnBrightnessChanged(double value)
    {
        OnPropertyChanged(nameof(BrightnessLabel));
        ApplyColorAdjustment();
    }

    partial void OnContrastChanged(double value)
    {
        OnPropertyChanged(nameof(ContrastLabel));
        ApplyColorAdjustment();
    }

    partial void OnGammaChanged(double value)
    {
        OnPropertyChanged(nameof(GammaLabel));
        ApplyColorAdjustment();
    }

    private ColorAdjustment CurrentColorAdjustment => new(Tone, Saturation, Brightness, Contrast, Gamma);

    private void ApplyColorAdjustment()
    {
        var adjustment = CurrentColorAdjustment;
        Presenter.SetColorAdjustment(adjustment);
        RefreshSelectedSnapshotColorAdjustment(adjustment);
    }

    private void RefreshSelectedSnapshotColorAdjustment(ColorAdjustment? adjustment = null)
    {
        if (SelectedWorkspaceTab is not SnapshotTab snapshot) return;
        snapshot.DisplayImage = ColorAdjustmentProcessor.TransformBitmapSource(
            snapshot.Image, adjustment ?? CurrentColorAdjustment);
    }

    partial void OnExposureSliderValueChanged(double value)
    {
        if (_syncing) return;
        double exposure = SliderToExposure(value, ExposureMinMs, ExposureMaxMs);
        exposure = Math.Clamp(RoundToOneSignificantDigit(exposure), ExposureMinMs, ExposureMaxMs);
        ExposureMs = exposure;

        double snappedPosition = ExposureToSlider(exposure, ExposureMinMs, ExposureMaxMs);
        if (Math.Abs(ExposureSliderValue - snappedPosition) > 0.01)
        {
            _syncing = true;
            ExposureSliderValue = snappedPosition;
            _syncing = false;
        }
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
        double pivot = Math.Clamp(30, minMs, maxMs);
        if (pivot <= minMs || pivot >= maxMs)
            return Math.Exp(Math.Log(minMs) + position * (Math.Log(maxMs) - Math.Log(minMs)));

        double logMin = Math.Log(minMs);
        double logPivot = Math.Log(pivot);
        double logMax = Math.Log(maxMs);
        return position <= 0.5
            ? Math.Exp(logMin + position * 2 * (logPivot - logMin))
            : Math.Exp(logPivot + (position - 0.5) * 2 * (logMax - logPivot));
    }

    private static double ExposureToSlider(double exposureMs, double minMs, double maxMs)
    {
        minMs = Math.Max(minMs, 0.001);
        if (maxMs <= minMs) return 0;
        double exposure = Math.Clamp(exposureMs, minMs, maxMs);
        double pivot = Math.Clamp(30, minMs, maxMs);
        if (pivot <= minMs || pivot >= maxMs)
            return 100 * (Math.Log(exposure) - Math.Log(minMs)) / (Math.Log(maxMs) - Math.Log(minMs));

        if (exposure <= pivot)
            return 50 * (Math.Log(exposure) - Math.Log(minMs)) / (Math.Log(pivot) - Math.Log(minMs));
        return 50 + 50 * (Math.Log(exposure) - Math.Log(pivot)) / (Math.Log(maxMs) - Math.Log(pivot));
    }

    private static double RoundToOneSignificantDigit(double value)
    {
        if (!double.IsFinite(value) || value <= 0) return 0;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        return Math.Round(value / magnitude, MidpointRounding.AwayFromZero) * magnitude;
    }

    private static string FormatExposure(double milliseconds)
    {
        double rounded = RoundToOneSignificantDigit(milliseconds);
        if (rounded <= 0) return "0";
        int exponent = (int)Math.Floor(Math.Log10(rounded));
        int decimals = Math.Max(0, -exponent);
        string format = decimals == 0 ? "0" : "0." + new string('0', decimals);
        return rounded.ToString(format, System.Globalization.CultureInfo.CurrentCulture);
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

    private void ApplySettings()
    {
        var s = _session.Settings;
        s.Codec = SelectedCodec.Codec;
        s.OutputDirectory = OutputDirectory;
        if (!string.Equals(_preferences.VideoDirectory, OutputDirectory, StringComparison.OrdinalIgnoreCase))
        {
            _preferences.VideoDirectory = OutputDirectory;
            _preferences.Save();
        }
        s.RecordFps = double.TryParse(FpsText.Replace(',', '.'), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var f) && f > 0 ? f : 0;
    }

    private void Tick()
    {
        var cam = _session.Camera;
        if (cam is null) return;
        var r = cam.CurrentResolution;
        FrameInfo = $"{r?.Width}x{r?.Height}   {cam.MeasuredFps:0.0} к/с   кадров: {cam.TotalFrames}";
        NotifyCalibrationState();
        if (_session.Recorder is { } rec)
        {
            RecordInfo = rec.Error is { } err
                ? "Ошибка записи: " + err
                : $"REC {rec.Duration:hh\\:mm\\:ss}   кадров {rec.Frames}, повторов {rec.RepeatedFrames}";
        }
    }

    private void OnCameraFaulted(object? sender, CameraFault fault)
    {
        _logger?.LogError("Camera fault {FaultKind}: {FaultMessage}", fault.Kind, fault.Message);
        App.Current.Dispatcher.BeginInvoke(() =>
        {
            Presenter.Attach(null);
            RecordSessionEvent("camera", "Сбой камеры: " + fault.Message);
            Status = "Сбой камеры; выполняется переподключение…";
            Warning = "Сбой камеры: " + fault.Message + ". Идёт автоматическое восстановление.";
            NotifyState();
        });
    }

    private void OnReconnectingChanged(bool isReconnecting)
    {
        App.Current.Dispatcher.BeginInvoke(() =>
        {
            if (isReconnecting)
                Status = "Переподключение камеры…";
        });
    }

    private void OnReconnectAttemptFailed(object? sender, CameraReconnectFailureEventArgs e)
    {
        _logger?.LogWarning(e.Error, "Reconnect attempt {Attempt} failed for {CameraName}", e.Attempt, e.Camera.Name);
        App.Current.Dispatcher.BeginInvoke(() =>
        {
            RecordSessionEvent("camera", $"Попытка переподключения {e.Attempt} не удалась: {e.Error.Message}");
            Status = $"Переподключение камеры: попытка {e.Attempt} не удалась";
            Warning = "Камера пока недоступна; приложение продолжит попытки автоматически. " + e.Error.Message;
        });
    }

    private void OnCameraReconnected(object? sender, CameraReconnectedEventArgs e)
    {
        _logger?.LogInformation("Camera {CameraName} reconnected", e.Camera.Info.Name);
        App.Current.Dispatcher.BeginInvoke(() =>
        {
            if (_session.Camera != e.Camera) return;
            Presenter.Attach(e.Camera);
            RecordSessionEvent("camera", $"Камера {e.Camera.Info.Name} повторно подключена.");
            e.Camera.ExposureChanged += OnExposureChanged;
            if (e.Camera.Controls is { } controls)
                controls.AutoExposure = _preferences.AutoExposureOnStartup;
            _syncing = true;
            Resolutions.Clear();
            foreach (var resolution in e.Camera.Info.Resolutions.Distinct().OrderBy(r => r.Area).ThenBy(r => r.Width))
                Resolutions.Add(resolution);
            SelectedCamera = e.Camera.Info;
            SelectedResolution = e.Camera.CurrentResolution;
            _syncing = false;
            LoadControls();
            FrameInfo = string.Empty;
            RecordInfo = string.Empty;
            Warning = !Ffmpeg.IsAvailable
                ? "ffmpeg не найден: запись видео недоступна. Установите: winget install Gyan.FFmpeg"
                : (!_session.MinResolutionSupported
                    ? $"Камера не поддерживает {_session.Settings.MinWidth}x{_session.Settings.MinHeight}; показаны все разрешения."
                    : null);
            Status = $"Камера восстановлена: {e.Camera.Info.Name}";
            NotifyState();
            NotifyCalibrationState();
        });
    }

}
