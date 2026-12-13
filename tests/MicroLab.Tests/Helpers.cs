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

    public static FrameLease WaitFrameLease(ICamera cam, int timeoutMs = 5000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            var lease = cam.AcquireLatestFrame();
            if (lease is not null) return lease;
            Thread.Sleep(10);
        }
        throw new TimeoutException("Нет кадров");
    }

    public static Frame WaitFrame(ICamera cam, int timeoutMs = 5000)
    {
        using var lease = WaitFrameLease(cam, timeoutMs);
        var f = lease.Frame;
        return new Frame(f.Width, f.Height, f.Format,
            f.Data.AsSpan(0, checked(f.Stride * f.Height)).ToArray(), f.Stride,
            f.Sequence, f.Timestamp);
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
