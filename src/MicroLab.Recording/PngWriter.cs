using System.Buffers.Binary;
using System.IO.Compression;
using MicroLab.Core;

namespace MicroLab.Recording;

/// <summary>Сохранение кадра в PNG без внешних библиотек (работает и вне WPF).</summary>
public static class PngWriter
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void Save(Frame frame, string path, CompressionLevel level = CompressionLevel.Fastest)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
        Write(frame, fs, level);
    }

    public static void Write(Frame f, Stream output, CompressionLevel level = CompressionLevel.Fastest)
    {
        bool gray = f.Format == PixelFormat.Gray8;
        int outBpp = gray ? 1 : 3;
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, f.Width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr[4..], f.Height);
        ihdr[8] = 8;                       // бит на канал
        ihdr[9] = (byte)(gray ? 0 : 2);    // 0 = серый, 2 = RGB
        ihdr[10] = ihdr[11] = ihdr[12] = 0;
        WriteChunk(output, "IHDR"u8, ihdr);

        using var idat = new MemoryStream();
        using (var z = new ZLibStream(idat, level, leaveOpen: true))
        {
            var row = new byte[1 + f.Width * outBpp]; // байт фильтра 0 + пиксели
            int inBpp = f.BytesPerPixel;
            for (int y = 0; y < f.Height; y++)
            {
                var src = f.Data.AsSpan(y * f.Stride, f.Width * inBpp);
                if (gray) src.CopyTo(row.AsSpan(1));
                else
                {
                    for (int x = 0, i = 0, o = 1; x < f.Width; x++, i += inBpp, o += 3)
                    {
                        row[o] = src[i + 2];     // R
                        row[o + 1] = src[i + 1]; // G
                        row[o + 2] = src[i];     // B
                    }
                }
                z.Write(row);
            }
        }
        WriteChunk(output, "IDAT"u8, idat.GetBuffer().AsSpan(0, (int)idat.Length));
        WriteChunk(output, "IEND"u8, []);
    }

    private static void WriteChunk(Stream s, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        s.Write(len);
        s.Write(type);
        s.Write(data);
        uint crc = Crc(Crc(0xFFFFFFFFu, type), data) ^ 0xFFFFFFFFu;
        BinaryPrimitives.WriteUInt32BigEndian(len, crc);
        s.Write(len);
    }

    private static uint Crc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte b in data) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }
}
