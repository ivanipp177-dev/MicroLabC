using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using MicroLab.Core;
using MicroLab.Recording;

namespace MicroLab.Tests;

public class PngWriterTests
{
    [Theory]
    [InlineData(PixelFormat.Bgr32)]
    [InlineData(PixelFormat.Bgr24)]
    [InlineData(PixelFormat.Gray8)]
    public void WritesValidPngWithCorrectPixels(PixelFormat fmt)
    {
        const int w = 7, h = 5;
        int bpp = fmt.BytesPerPixel(), stride = w * bpp + 3; // stride с запасом
        var data = new byte[stride * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                for (int c = 0; c < bpp; c++)
                    data[y * stride + x * bpp + c] = (byte)(x * 30 + y * 7 + c * 50);
        var frame = new Frame(w, h, fmt, data, stride, 0, DateTimeOffset.Now);

        var ms = new MemoryStream();
        PngWriter.Write(frame, ms);
        var png = ms.ToArray();

        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
        int pos = 8, width = 0, height = 0, colorType = -1;
        var idat = new MemoryStream();
        while (pos < png.Length)
        {
            int len = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(pos));
            string type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
            var body = png.AsSpan(pos + 8, len);
            if (type == "IHDR")
            {
                width = BinaryPrimitives.ReadInt32BigEndian(body);
                height = BinaryPrimitives.ReadInt32BigEndian(body[4..]);
                colorType = body[9];
            }
            else if (type == "IDAT") idat.Write(body);
            pos += 12 + len;
        }
        Assert.Equal(w, width);
        Assert.Equal(h, height);
        int outCh = fmt == PixelFormat.Gray8 ? 1 : 3;
        Assert.Equal(fmt == PixelFormat.Gray8 ? 0 : 2, colorType);

        idat.Position = 0;
        using var z = new ZLibStream(idat, CompressionMode.Decompress);
        var raw = new MemoryStream(); z.CopyTo(raw);
        var px = raw.ToArray();
        int rowLen = 1 + w * outCh;
        Assert.Equal(rowLen * h, px.Length);
        for (int y = 0; y < h; y++)
        {
            Assert.Equal(0, px[y * rowLen]); // фильтр None
            for (int x = 0; x < w; x++)
            {
                int s = y * stride + x * bpp, d = y * rowLen + 1 + x * outCh;
                if (outCh == 1) Assert.Equal(data[s], px[d]);
                else
                {
                    Assert.Equal(data[s + 2], px[d]);     // R
                    Assert.Equal(data[s + 1], px[d + 1]); // G
                    Assert.Equal(data[s], px[d + 2]);     // B
                }
            }
        }
    }
}

public class VideoRecorderTests
{
    [FfmpegFact]
    public void RecordsConstantFpsVideoOfRealDuration()
    {
        const int w = 320, h = 240;
        var data = new byte[w * h * 4];
        using var frame = new Frame(w, h, PixelFormat.Bgr32, data, w * 4, 0, DateTimeOffset.Now);
        string path = Path.Combine(Helpers.TempDir(), "t.mp4");
        using var rec = VideoRecorder.Start(new VideoRecordingOptions(path, w, h, PixelFormat.Bgr32, 20), frame.AcquireLease);
        Thread.Sleep(1500);
        var r = rec.Stop();
        Assert.True(File.Exists(path));
        Assert.InRange(r.Duration.TotalSeconds, 1.2, 2.0);
        double probed = ProbeDuration(path);
        if (probed > 0) Assert.InRange(probed, 1.2, 2.1);
    }

    [FfmpegFact]
    public void FailsCleanlyWhenNoFramesEver()
    {
        string path = Path.Combine(Helpers.TempDir(), "empty.mp4");
        using var rec = VideoRecorder.Start(new VideoRecordingOptions(path, 64, 64, PixelFormat.Bgr32, 10), () => (FrameLease?)null);
        Thread.Sleep(300);
        var ex = Record.Exception(() => rec.Stop());
        // либо пустая запись без кадров, либо понятная ошибка — но не зависание
        Assert.True(ex is null or InvalidOperationException);
    }

    internal static double ProbeDuration(string path)
    {
        try
        {
            var psi = new ProcessStartInfo("ffprobe", $"-v error -show_entries format=duration -of csv=p=0 \"{path}\"")
            { RedirectStandardOutput = true, UseShellExecute = false };
            using var p = Process.Start(psi)!;
            string s = p.StandardOutput.ReadToEnd(); p.WaitForExit();
            return double.Parse(s.Trim(), System.Globalization.CultureInfo.InvariantCulture);
        }
        catch { return 0; }
    }
}
