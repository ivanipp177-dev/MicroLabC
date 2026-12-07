using System.Diagnostics;

namespace MicroLab.Recording;

/// <summary>Поиск ffmpeg: рядом с программой, затем в PATH.</summary>
public static class Ffmpeg
{
    private static readonly Lazy<string?> Cached = new(Find);

    public static string? Path => Cached.Value;
    public static bool IsAvailable => Path is not null;

    private static string? Find()
    {
        string exe = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        string local = System.IO.Path.Combine(AppContext.BaseDirectory, exe);
        if (File.Exists(local)) return local;
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, "-version")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            if (p is null) return null;
            p.StandardOutput.ReadToEnd();
            p.WaitForExit(5000);
            return p.ExitCode == 0 ? exe : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
