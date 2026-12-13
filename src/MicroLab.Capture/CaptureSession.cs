using MicroLab.Core;
using MicroLab.Recording;
using Microsoft.Extensions.DependencyInjection;

namespace MicroLab.Capture;

/// <summary>Настройки захвата.</summary>
public sealed class CaptureSettings
{
    public int MinWidth { get; set; } = ResolutionPolicy.DefaultMinWidth;
    public int MinHeight { get; set; } = ResolutionPolicy.DefaultMinHeight;
    public Resolution? VideoResolution { get; set; }
    public Resolution? PhotoResolution { get; set; }
    public string SnapshotPrefix { get; set; } = "snap";
    /// <summary>Папка снимков; пустая строка означает использовать OutputDirectory.</summary>
    public string SnapshotDirectory { get; set; } = string.Empty;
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
            var allResolutions = info.Resolutions.Distinct().OrderBy(r => r.Area).ThenBy(r => r.Width).ToArray();
            var preferred = Settings.VideoResolution is { } saved
                ? allResolutions.FirstOrDefault(r => r.Index == saved.Index && r.Width == saved.Width && r.Height == saved.Height)
                : default;
            var initial = Settings.VideoResolution is not null && allResolutions.Contains(preferred)
                ? preferred
                : Resolutions[0];
            cam.Start(initial);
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
        using var initialLease = cam.AcquireLatestFrame()
            ?? throw new InvalidOperationException("Камера ещё не прислала ни одного кадра.");
        var frame = initialLease.Frame;
        string path = Path.Combine(Settings.OutputDirectory, $"video_{DateTime.Now:yyyyMMdd_HHmmss}{Settings.Codec.Extension()}");
        var options = new VideoRecordingOptions(path, frame.Width, frame.Height, frame.Format, EffectiveRecordFps(), Settings.Codec);
        _recorder = VideoRecorder.Start(options, cam.AcquireLatestFrame);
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
        using var lease = CapturePhotoFrame();
        var frame = lease.Frame;
        string prefix = SanitizeFileName(Settings.SnapshotPrefix);
        if (string.IsNullOrWhiteSpace(prefix)) prefix = "snap";
        string directory = string.IsNullOrWhiteSpace(Settings.SnapshotDirectory)
            ? Settings.OutputDirectory
            : Settings.SnapshotDirectory;
        string path = Path.Combine(directory, $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
        PngWriter.Save(frame, path);
        return path;
    }

    /// <summary>Получить кадр в разрешении для фото и затем вернуть камеру в режим видео.</summary>
    public FrameLease CapturePhotoFrame()
    {
        var cam = Camera ?? throw new InvalidOperationException("Камера не открыта.");
        var previousResolution = cam.CurrentResolution;
        Resolution? photoResolution = null;
        if (Settings.PhotoResolution is { } preferred)
            photoResolution = cam.Info.Resolutions.FirstOrDefault(r => r.Index == preferred.Index &&
                r.Width == preferred.Width && r.Height == preferred.Height);
        if (photoResolution is { Width: 0 }) photoResolution = null;
        var targetResolution = photoResolution ?? previousResolution;
        bool changedResolution = targetResolution is { } target && target != previousResolution;
        if (changedResolution && IsRecording)
            throw new InvalidOperationException("Остановите запись, чтобы камера могла переключиться на разрешение для фото.");

        FrameLease? lease = cam.AcquireLatestFrame() ?? throw new InvalidOperationException("Нет кадра для снимка.");
        try
        {
            if (changedResolution && targetResolution is { } photo)
            {
                lease.Dispose();
                lease = null;
                cam.Start(photo);
                var deadline = DateTime.UtcNow.AddSeconds(3);
                while (DateTime.UtcNow < deadline)
                {
                    Thread.Sleep(20);
                    var next = cam.AcquireLatestFrame();
                    if (next is null) continue;
                    if (next.Frame.Width == photo.Width && next.Frame.Height == photo.Height)
                    {
                        lease = next;
                        break;
                    }
                    next.Dispose();
                }
                if (lease is null)
                    throw new InvalidOperationException("Не удалось получить кадр в выбранном разрешении для фото.");
            }

            if (lease is null)
                throw new InvalidOperationException("Нет кадра для снимка.");
        }
        catch
        {
            lease?.Dispose();
            if (changedResolution && previousResolution is { } restoreAfterFailure)
            {
                try { cam.Start(restoreAfterFailure); } catch { /* preserve the original failure */ }
            }
            throw;
        }

        if (changedResolution && previousResolution is { } restore)
        {
            try { cam.Start(restore); }
            catch
            {
                lease?.Dispose();
                throw;
            }
        }
        return lease ?? throw new InvalidOperationException("Нет кадра для снимка.");
    }

    private static string SanitizeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string((value ?? string.Empty).Where(c => !invalid.Contains(c)).ToArray()).Trim();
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
