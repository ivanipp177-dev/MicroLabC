namespace MicroLab.Recording;

public enum VideoCodec
{
    /// <summary>H.264 в .mp4 — компактно, открывается везде.</summary>
    H264,
    /// <summary>MJPEG в .avi — высокое качество, большие файлы.</summary>
    Mjpeg,
    /// <summary>FFV1 в .mkv — без потерь, для измерений.</summary>
    Ffv1,
}

public static class VideoCodecExtensions
{
    public static string Extension(this VideoCodec c) => c switch
    {
        VideoCodec.H264 => ".mp4",
        VideoCodec.Mjpeg => ".avi",
        VideoCodec.Ffv1 => ".mkv",
        _ => throw new ArgumentOutOfRangeException(nameof(c)),
    };

    public static string DisplayName(this VideoCodec c) => c switch
    {
        VideoCodec.H264 => "H.264 (.mp4) — компактно",
        VideoCodec.Mjpeg => "MJPEG (.avi) — высокое качество",
        VideoCodec.Ffv1 => "FFV1 (.mkv) — без потерь",
        _ => c.ToString(),
    };

    internal static string[] FfmpegArgs(this VideoCodec c) => c switch
    {
        VideoCodec.H264 => ["-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p", "-movflags", "+faststart"],
        VideoCodec.Mjpeg => ["-c:v", "mjpeg", "-q:v", "2", "-pix_fmt", "yuvj422p"],
        VideoCodec.Ffv1 => ["-c:v", "ffv1", "-level", "3", "-threads", "4"],
        _ => throw new ArgumentOutOfRangeException(nameof(c)),
    };
}
