using System.Diagnostics;
using System.Globalization;
using MicroLab.Core;

namespace MicroLab.Recording;

public sealed record VideoRecordingOptions(
    string Path,
    int Width,
    int Height,
    PixelFormat Format,
    double Fps,
    VideoCodec Codec = VideoCodec.H264);

public sealed record RecordingResult(string Path, TimeSpan Duration, long Frames, long RepeatedFrames);

/// <summary>
/// Запись видео через ffmpeg с постоянной частотой кадров.
/// Раз в 1/fps секунды берётся последний кадр источника: если камера медленнее — кадр
/// повторяется, если быстрее — лишние пропускаются. Длительность файла = реальное время записи.
/// </summary>
public sealed class VideoRecorder : IDisposable
{
    private readonly Func<Frame?> _source;
    private readonly Process _ffmpeg;
    private readonly Thread _thread;
    private readonly Task<string> _stderr;
    private volatile bool _stop;
    private long _frames;
    private long _repeated;
    private string? _error;

    private VideoRecorder(VideoRecordingOptions options, Func<Frame?> source, Process ffmpeg)
    {
        Options = options;
        _source = source;
        _ffmpeg = ffmpeg;
        _stderr = ffmpeg.StandardError.ReadToEndAsync(); // не даём каналу stderr переполниться
        _thread = new Thread(Run) { IsBackground = true, Name = "VideoRecorder" };
        _thread.Start();
    }

    public VideoRecordingOptions Options { get; }
    public long Frames => Interlocked.Read(ref _frames);
    public long RepeatedFrames => Interlocked.Read(ref _repeated);
    public TimeSpan Duration => TimeSpan.FromSeconds(Frames / Options.Fps);
    public string? Error => Volatile.Read(ref _error);
    public bool IsRunning => _thread.IsAlive;

    /// <summary>Начать запись. <paramref name="source"/> возвращает последний кадр камеры.</summary>
    public static VideoRecorder Start(VideoRecordingOptions options, Func<Frame?> source)
    {
        if (options.Fps <= 0) throw new ArgumentOutOfRangeException(nameof(options), "Fps должен быть > 0.");
        string ffmpeg = Ffmpeg.Path ?? throw new InvalidOperationException(
            "ffmpeg не найден. Установите: winget install Gyan.FFmpeg, или положите ffmpeg.exe рядом с программой.");
        string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(options.Path))!;
        Directory.CreateDirectory(dir);

        string pixFmt = options.Format switch
        {
            PixelFormat.Bgr32 => "bgr0",
            PixelFormat.Bgr24 => "bgr24",
            PixelFormat.Gray8 => "gray",
            _ => throw new NotSupportedException(options.Format.ToString()),
        };
        var psi = new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = false,
        };
        string[] args =
        [
            "-hide_banner", "-loglevel", "error", "-y",
            "-f", "rawvideo", "-pix_fmt", pixFmt,
            "-s", $"{options.Width}x{options.Height}",
            "-r", options.Fps.ToString(CultureInfo.InvariantCulture),
            "-i", "-",
            .. options.Codec.FfmpegArgs(),
            options.Path,
        ];
        foreach (var a in args) psi.ArgumentList.Add(a);
        var p = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить ffmpeg.");
        return new VideoRecorder(options, source, p);
    }

    private void Run()
    {
        var o = Options;
        int bpp = o.Format.BytesPerPixel();
        int packed = o.Width * bpp;
        var blank = new byte[packed * o.Height];
        var period = 1.0 / o.Fps;
        var sw = Stopwatch.StartNew();
        long lastSeq = -1;
        Frame? lastFrame = null;
        var stdin = _ffmpeg.StandardInput.BaseStream;
        try
        {
            while (!_stop)
            {
                var f = _source();
                bool fits = f is not null && f.Width == o.Width && f.Height == o.Height && f.Format == o.Format;
                if (fits && ReferenceEquals(f, lastFrame) && _frames > 0) Interlocked.Increment(ref _repeated);
                else if (fits && f!.Sequence == lastSeq && _frames > 0) Interlocked.Increment(ref _repeated);
                if (fits)
                {
                    lastFrame = f;
                    lastSeq = f!.Sequence;
                    if (f.Stride == packed) stdin.Write(f.Data, 0, packed * o.Height);
                    else for (int y = 0; y < o.Height; y++) stdin.Write(f.Data, y * f.Stride, packed);
                }
                else
                {
                    stdin.Write(blank);
                }
                long n = Interlocked.Increment(ref _frames);
                // ждём следующий кадр по «часам», без накопления ошибки
                double wait = n * period - sw.Elapsed.TotalSeconds;
                while (wait > 0 && !_stop)
                {
                    Thread.Sleep(TimeSpan.FromSeconds(Math.Min(wait, 0.05)));
                    wait = n * period - sw.Elapsed.TotalSeconds;
                }
            }
        }
        catch (IOException ex)
        {
            Volatile.Write(ref _error, "ffmpeg перестал принимать кадры: " + ex.Message);
        }
        finally
        {
            try { stdin.Close(); } catch (IOException) { }
            _ffmpeg.WaitForExit();
            string log = _stderr.GetAwaiter().GetResult().Trim();
            if (_ffmpeg.ExitCode != 0)
                Volatile.Write(ref _error, $"ffmpeg завершился с кодом {_ffmpeg.ExitCode}. {Tail(log)}".Trim());
            else if (_error is not null && log.Length > 0)
                Volatile.Write(ref _error, _error + " " + Tail(log));
        }
    }

    private static string Tail(string s) => s.Length > 600 ? s[^600..] : s;

    /// <summary>Остановить запись и дождаться, пока ffmpeg допишет файл.</summary>
    public RecordingResult Stop()
    {
        _stop = true;
        _thread.Join();
        if (Error is { } e) throw new InvalidOperationException(e);
        return new RecordingResult(Options.Path, Duration, Frames, RepeatedFrames);
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join();
        _ffmpeg.Dispose();
    }
}
