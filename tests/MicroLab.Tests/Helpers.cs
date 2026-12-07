using MicroLab.Core;

namespace MicroLab.Tests;

internal static class Helpers
{
    public static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "microlab-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    public static Frame WaitFrame(ICamera cam, int timeoutMs = 5000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            if (cam.LatestFrame is { } f) return f;
            Thread.Sleep(10);
        }
        throw new TimeoutException("Нет кадров");
    }

    public static bool WaitUntil(Func<bool> cond, int timeoutMs = 5000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs) { if (cond()) return true; Thread.Sleep(10); }
        return cond();
    }
}

/// <summary>Тест, который пропускается без ffmpeg.</summary>
public sealed class FfmpegFactAttribute : FactAttribute
{
    public FfmpegFactAttribute()
    {
        if (!MicroLab.Recording.Ffmpeg.IsAvailable) Skip = "ffmpeg не найден";
    }
}
