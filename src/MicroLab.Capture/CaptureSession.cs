using MicroLab.Core;
using MicroLab.Recording;
using Microsoft.Extensions.DependencyInjection;

namespace MicroLab.Capture;

/// <summary>Настройки захвата.</summary>
public sealed class CaptureSettings
{
    public int MinWidth { get; set; } = ResolutionPolicy.DefaultMinWidth;
    public int MinHeight { get; set; } = ResolutionPolicy.DefaultMinHeight;
    public string OutputDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "video");
    public VideoCodec Codec { get; set; } = VideoCodec.H264;
    /// <summary>Частота записи; 0 — по фактической частоте камеры.</summary>
    public double RecordFps { get; set; }
}

/// <summary>
/// Сеанс захвата: открытие камеры, выбор разрешения по правилу «не меньше Min», запись и снимки.
/// Не зависит от WPF — используется основной программой, тестовыми приложениями и тестами.
/// Методы вызываются из одного (UI) потока; события камеры пробрасываются как есть (из потока камеры).
/// </summary>
public sealed class CaptureSession : IDisposable
{
    private readonly IReadOnlyList<ICameraProvider> _providers;
    private VideoRecorder? _recorder;

    public CaptureSession(IEnumerable<ICameraProvider> providers, CaptureSettings settings)
    {
        _providers = providers.ToList();
        Settings = settings;
    }

    public CaptureSettings Settings { get; }
    public ICamera? Camera { get; private set; }
    /// <summary>Разрешения, доступные пользователю (после фильтра), по возрастанию.</summary>
    public IReadOnlyList<Resolution> Resolutions { get; private set; } = [];
    /// <summary>false — камера не поддерживает минимальное разрешение, показаны все.</summary>
    public bool MinResolutionSupported { get; private set; } = true;
    public bool IsRecording => _recorder is not null;
    public VideoRecorder? Recorder => _recorder;

    /// <summary>Камера сообщила о сбое (из потока камеры). Запись к этому моменту уже остановлена.</summary>
    public event EventHandler<CameraFault>? CameraFaulted;

    public IReadOnlyList<CameraInfo> FindCameras()
    {
        var list = new List<CameraInfo>();
        foreach (var p in _providers) list.AddRange(p.Enumerate());
        return list;
    }

    /// <summary>Открыть камеру и запустить её в наименьшем подходящем разрешении.</summary>
    public ICamera Open(CameraInfo info)
    {
        Close();
        var provider = _providers.FirstOrDefault(p => p.Name == info.Provider)
            ?? throw new InvalidOperationException($"Нет модуля камер «{info.Provider}».");
        Resolutions = ResolutionPolicy.AtLeast(info.Resolutions, Settings.MinWidth, Settings.MinHeight, out bool found);
        MinResolutionSupported = found;
        if (Resolutions.Count == 0) throw new InvalidOperationException("Камера не сообщила ни одного разрешения.");
        var cam = provider.Open(info);
        cam.Faulted += OnFaulted;
        try
        {
            cam.Start(Resolutions[0]);
        }
        catch
        {
            cam.Faulted -= OnFaulted;
            cam.Dispose();
            throw;
        }
        Camera = cam;
        return cam;
    }

    public void ChangeResolution(Resolution r)
    {
        var cam = Camera ?? throw new InvalidOperationException("Камера не открыта.");
        if (IsRecording) throw new InvalidOperationException("Остановите запись перед сменой разрешения.");
        cam.Start(r);
    }

    public void Close()
    {
        TryStopRecording();
        if (Camera is { } c)
        {
            c.Faulted -= OnFaulted;
            c.Dispose();
        }
        Camera = null;
        Resolutions = [];
    }

    private void OnFaulted(object? sender, CameraFault fault)
    {
        if (fault.Kind != CameraFaultKind.NoFrameTimeout) TryStopRecording();
        CameraFaulted?.Invoke(this, fault);
    }

    private void TryStopRecording()
    {
        var r = Interlocked.Exchange(ref _recorder, null);
        if (r is null) return;
        try { r.Stop(); } catch (InvalidOperationException) { }
        r.Dispose();
    }

    /// <summary>Частота, с которой будет идти запись при текущих настройках.</summary>
    public double EffectiveRecordFps()
    {
        if (Settings.RecordFps > 0) return Settings.RecordFps;
        double fps = Camera?.MeasuredFps ?? 0;
        return fps > 0.5 ? Math.Max(1, Math.Round(fps)) : 25;
    }

    public VideoRecorder StartRecording()
    {
        var cam = Camera ?? throw new InvalidOperationException("Камера не открыта.");
        if (IsRecording) return _recorder!;
        var frame = cam.LatestFrame ?? throw new InvalidOperationException("Камера ещё не прислала ни одного кадра.");
        string path = Path.Combine(Settings.OutputDirectory, $"video_{DateTime.Now:yyyyMMdd_HHmmss}{Settings.Codec.Extension()}");
        var options = new VideoRecordingOptions(path, frame.Width, frame.Height, frame.Format, EffectiveRecordFps(), Settings.Codec);
        _recorder = VideoRecorder.Start(options, () => cam.LatestFrame);
        return _recorder;
    }

    public RecordingResult StopRecording()
    {
        var r = Interlocked.Exchange(ref _recorder, null) ?? throw new InvalidOperationException("Запись не идёт.");
        try { return r.Stop(); }
        finally { r.Dispose(); }
    }

    /// <summary>Сохранить текущий кадр в PNG. Возвращает путь к файлу.</summary>
    public string Snapshot()
    {
        var frame = Camera?.LatestFrame ?? throw new InvalidOperationException("Нет кадра для снимка.");
        string path = Path.Combine(Settings.OutputDirectory, $"snap_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
        PngWriter.Save(frame, path);
        return path;
    }

    public void Dispose() => Close();
}

/// <summary>Модуль сеанса захвата.</summary>
public sealed class CaptureModule : IMicroLabModule
{
    public string Name => "Сеанс захвата";
    public void Register(IServiceCollection services)
    {
        services.AddSingleton<CaptureSettings>();
        services.AddSingleton<CaptureSession>();
    }
}
