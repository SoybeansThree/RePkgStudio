using System.Buffers.Binary;
using System.Text;

namespace RePkgStudio.Core.Services;

/// <summary>不依赖 WPF/System.Drawing 的轻量图片尺寸探测，供分类与测试使用。</summary>
public static class ImageProbe
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".tga", ".dds",
    };

    public static bool IsClassifiedImage(string path) => ImageExtensions.Contains(Path.GetExtension(path));

    public static bool TryReadDimensions(string path, out int width, out int height)
    {
        width = 0;
        height = 0;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return TryReadDimensions(stream, Path.GetExtension(path), out width, out height);
        }
        catch
        {
            return false;
        }
    }

    public static bool TryReadDimensions(Stream stream, string extension, out int width, out int height)
    {
        width = 0;
        height = 0;
        try
        {
            return extension.ToLowerInvariant() switch
            {
                ".png" => TryPng(stream, out width, out height),
                ".gif" => TryGif(stream, out width, out height),
                ".jpg" or ".jpeg" => TryJpeg(stream, out width, out height),
                ".bmp" => TryBmp(stream, out width, out height),
                ".webp" => TryWebP(stream, out width, out height),
                _ => false,
            };
        }
        catch
        {
            width = 0;
            height = 0;
            return false;
        }
    }

    private static bool TryPng(Stream stream, out int width, out int height)
    {
        Span<byte> header = stackalloc byte[24];
        width = height = 0;
        if (stream.Read(header) < 24 || header[0] != 0x89 || header[1] != 0x50 || header[2] != 0x4E || header[3] != 0x47)
        {
            return false;
        }

        width = BinaryPrimitives.ReadInt32BigEndian(header.Slice(16, 4));
        height = BinaryPrimitives.ReadInt32BigEndian(header.Slice(20, 4));
        return IsSane(width, height);
    }

    private static bool TryGif(Stream stream, out int width, out int height)
    {
        Span<byte> header = stackalloc byte[10];
        width = height = 0;
        if (stream.Read(header) < 10 || header[0] != (byte)'G' || header[1] != (byte)'I' || header[2] != (byte)'F')
        {
            return false;
        }

        width = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(6, 2));
        height = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(8, 2));
        return IsSane(width, height);
    }

    private static bool TryBmp(Stream stream, out int width, out int height)
    {
        Span<byte> header = stackalloc byte[26];
        width = height = 0;
        if (stream.Read(header) < 26 || header[0] != (byte)'B' || header[1] != (byte)'M')
        {
            return false;
        }

        width = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(18, 4));
        height = Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(header.Slice(22, 4)));
        return IsSane(width, height);
    }

    private static bool TryJpeg(Stream stream, out int width, out int height)
    {
        width = height = 0;
        Span<byte> buffer = stackalloc byte[2];
        if (stream.Read(buffer) < 2 || buffer[0] != 0xFF || buffer[1] != 0xD8)
        {
            return false;
        }

        Span<byte> lengthBytes = stackalloc byte[2];
        Span<byte> sof = stackalloc byte[5];
        while (true)
        {
            // 找到下一个标记 0xFF
            int value = stream.ReadByte();
            if (value < 0)
            {
                return false;
            }

            if (value != 0xFF)
            {
                continue;
            }

            int marker;
            do
            {
                marker = stream.ReadByte();
            }
            while (marker == 0xFF);

            if (marker < 0 || marker == 0xD9 || marker == 0xDA)
            {
                return false;
            }

            if (marker is 0x01 or (>= 0xD0 and <= 0xD8))
            {
                continue;
            }

            if (stream.Read(lengthBytes) < 2)
            {
                return false;
            }

            int length = BinaryPrimitives.ReadUInt16BigEndian(lengthBytes);
            if (length < 2)
            {
                return false;
            }

            var isSof = marker is >= 0xC0 and <= 0xCF && marker is not 0xC4 and not 0xC8 and not 0xCC;
            if (isSof)
            {
                if (stream.Read(sof) < 5)
                {
                    return false;
                }

                height = BinaryPrimitives.ReadUInt16BigEndian(sof.Slice(1, 2));
                width = BinaryPrimitives.ReadUInt16BigEndian(sof.Slice(3, 2));
                return IsSane(width, height);
            }

            if (!Skip(stream, length - 2))
            {
                return false;
            }
        }
    }

    private static bool TryWebP(Stream stream, out int width, out int height)
    {
        width = height = 0;
        Span<byte> header = stackalloc byte[30];
        if (stream.Read(header) < 30 || !header.Slice(0, 4).SequenceEqual("RIFF"u8) || !header.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return false;
        }

        var chunk = Encoding.ASCII.GetString(header.Slice(12, 4));
        if (chunk == "VP8X")
        {
            width = 1 + (header[24] | (header[25] << 8) | (header[26] << 16));
            height = 1 + (header[27] | (header[28] << 8) | (header[29] << 16));
            return IsSane(width, height);
        }

        if (chunk == "VP8L")
        {
            if (header[20] != 0x2F)
            {
                return false;
            }

            uint bits = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(21, 4));
            width = (int)(bits & 0x3FFF) + 1;
            height = (int)((bits >> 14) & 0x3FFF) + 1;
            return IsSane(width, height);
        }

        if (chunk == "VP8 ")
        {
            // frame tag(3) + start code(3) + 16bit w/h
            if (header[23] != 0x9D || header[24] != 0x01 || header[25] != 0x2A)
            {
                return false;
            }

            width = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(26, 2)) & 0x3FFF;
            height = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(28, 2)) & 0x3FFF;
            return IsSane(width, height);
        }

        return false;
    }

    private static bool Skip(Stream stream, int count)
    {
        if (stream.CanSeek)
        {
            if (stream.Position + count > stream.Length)
            {
                return false;
            }

            stream.Seek(count, SeekOrigin.Current);
            return true;
        }

        Span<byte> scratch = stackalloc byte[1024];
        while (count > 0)
        {
            var read = stream.Read(scratch[..Math.Min(scratch.Length, count)]);
            if (read <= 0)
            {
                return false;
            }

            count -= read;
        }

        return true;
    }

    private static bool IsSane(int width, int height) => width is > 0 and <= 65535 && height is > 0 and <= 65535;
}
